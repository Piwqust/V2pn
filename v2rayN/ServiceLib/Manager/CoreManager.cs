namespace ServiceLib.Manager;

/// <summary>
/// Core process processing class
/// </summary>
public class CoreManager
{
    private static readonly Lazy<CoreManager> _instance = new(() => new());
    public static CoreManager Instance => _instance.Value;
    private Config _config;

    [SupportedOSPlatform("windows")]
    private WindowsJobService? _processJob;

    private ProcessService? _processService;
    private ProcessService? _processPreService;
    private readonly Dictionary<int, DateTime> _launched = [];

    public int? ActiveMainPid => RunningPid(_processService);
    public int? ActiveHelperPid => RunningPid(_processPreService);

    private static int? RunningPid(ProcessService? service)
    {
        try
        {
            return service is { HasExited: false } ? service.Id : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private bool _linuxSudo = false;
    private Func<bool, string, Task>? _updateFunc;
    private const string _tag = "CoreHandler";

    /// <summary>V2pn: the main core process is running.</summary>
    public bool IsCoreAlive
    {
        get
        {
            // Snapshot: CoreStop disposes the process and clears the field from another thread.
            var proc = _processService;
            try
            {
                return proc is { HasExited: false };
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// V2pn: the connection runs as the mode asked: the main core, and the helper (the tunnel's) when the mode has one.
    /// <see cref="IsCoreAlive"/> alone said "running" for a tunnel whose helper had exited, so nothing restarted it.
    /// </summary>
    public bool IsConnectionAlive
    {
        get
        {
            var main = _processService;
            var helper = _processPreService;
            try
            {
                return ConnectionAlive(main is { HasExited: false }, helper != null, helper is { HasExited: false });
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    internal static bool ConnectionAlive(bool mainAlive, bool hasHelper, bool helperAlive) =>
        mainAlive && (!hasHelper || helperAlive);

    // How long a core that exited gets to deliver the last of what it wrote.
    private static readonly TimeSpan OutputDrain = TimeSpan.FromSeconds(2);

    /// <summary>V2pn: what the core that stopped wrote about why (V2pnCoreError); null when none did, or nothing stopped.</summary>
    public async Task<V2pnCoreError?> ReadCoreErrorAsync()
    {
        foreach (var proc in new[] { _processService, _processPreService })
        {
            try
            {
                if (proc is not { HasExited: true })
                {
                    continue;
                }
                await proc.DrainOutputAsync(OutputDrain);
                if (V2pnCoreError.Read(proc.OutputTail) is { } error)
                {
                    return error;
                }
            }
            catch (InvalidOperationException)
            {
                // Disposed meanwhile: it was stopped on purpose.
            }
        }
        return null;
    }

    // V2pn: a core that exited while it was being started; what it said goes with the failure.
    private sealed class CoreExitedAtOnceException(string message, V2pnCoreError? error) : Exception(message)
    {
        public V2pnCoreError? Error { get; } = error;
    }

    public async Task Init(Config config, Func<bool, string, Task> updateFunc)
    {
        _config = config;
        _updateFunc = updateFunc;

        //Copy the bin folder to the storage location (for init)
        if (Environment.GetEnvironmentVariable(Global.LocalAppData) == "1")
        {
            var fromPath = Utils.GetBaseDirectory("bin");
            var toPath = Utils.GetBinPath("");
            if (fromPath != toPath)
            {
                FileUtils.CopyDirectory(fromPath, toPath, true, false);
            }
        }

        if (Utils.IsNonWindows())
        {
            // V2pn: no job object here, so a core outlives a V2pn that was force-quit or crashed.
            V2pnConnection.StopLeftoverCores();
            var coreInfo = CoreInfoManager.Instance.GetCoreInfo();
            foreach (var it in coreInfo)
            {
                if (it.CoreType == ECoreType.v2rayN)
                {
                    if (Utils.UpgradeAppExists(out var upgradeFileName))
                    {
                        await Utils.SetLinuxChmod(upgradeFileName);
                    }
                    continue;
                }

                foreach (var name in it.CoreExes)
                {
                    var exe = Utils.GetBinPath(Utils.GetExeName(name), it.CoreType.ToString());
                    if (File.Exists(exe))
                    {
                        await Utils.SetLinuxChmod(exe);
                    }
                }
            }
        }
    }

    // V2pn: starting and stopping the connection's cores never overlap: a stop that came from the update window or from a
    // failure while a start was running used to reach the process fields half way through the other's work.
    private readonly SemaphoreSlim _lifecycle = new(1, 1);

    private volatile V2pnPreparedConnection? _active;
    private volatile V2pnPreparedConnection? _verified;

    internal void Verified(AvailabilityProbeEndpoint endpoint)
    {
        var current = _active;
        if (current?.Scope != null && ReferenceEquals(current.Probe, endpoint) && IsConnectionAlive)
        {
            _verified = current;
        }
    }

    internal V2pnPreparedConnection? Fallback(string? scope)
        => _verified is { } known && known.Compatible(scope) ? known : null;

    internal bool IsRunning(V2pnPreparedConnection plan) => ReferenceEquals(plan, _active) && IsConnectionAlive;

    internal V2pnPreparedConnection? RunningVerified => _verified is { } known && IsRunning(known) ? known : null;

    /// <summary>Build and validate both configurations while the existing connection is still intact.</summary>
    internal async Task<V2pnPreparedConnection?> PrepareAsync(CoreConfigContext? mainContext, CoreConfigContext? preContext,
        string? scope = null)
    {
        try
        {
            if (mainContext == null)
            {
                await UpdateFunc(false, ResUI.CheckServerSettings);
                return null;
            }
            if (await PrepareOneAsync(mainContext) is not { } main)
            {
                return null;
            }
            var helper = preContext == null ? null : await PrepareOneAsync(preContext);
            if (preContext != null && helper == null)
            {
                return null;
            }
            return new(main, helper, mainContext.Node.GetSummary(), mainContext.AvailabilityProbe, scope)
            {
                ProfileId = mainContext.Node.IndexId,
            };
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(PrepareAsync), ex);
            V2pnCoreWatch.NoteProblem(ResUI.FailedGenDefaultConfiguration);
            await UpdateFunc(true, ResUI.FailedGenDefaultConfiguration);
            return null;
        }
    }

    private async Task<V2pnPreparedCore?> PrepareOneAsync(CoreConfigContext context)
    {
        var path = Utils.GetBinConfigPath($"preflight-{Guid.NewGuid():N}.json");
        try
        {
            var result = await CoreConfigHandler.GenerateClientConfig(context, path);
            var type = context.RunCoreType;
            var info = CoreInfoManager.Instance.GetCoreInfo(type);
            var error = ResUI.FailedToRunCore;
            var exe = info == null ? null : CoreInfoManager.Instance.GetCoreExecFile(info, out error);
            var check = !result.Success || string.IsNullOrEmpty(exe) ? new(false)
                : V2pnCorePreflight.Supported(type) ? await V2pnCorePreflight.CheckAsync(type, exe, path) : new(true);
            if (!check.Accepted)
            {
                var reason = !result.Success ? result.Msg ?? ResUI.FailedGenDefaultConfiguration
                    : string.IsNullOrEmpty(exe) ? error
                    : check.Error is { } said ? $"{string.Format(ResUI.MsgV2pnPreflightFailed, type)} {said.Line}"
                    : string.Format(ResUI.MsgV2pnPreflightFailed, type);
                // The core never ran, so nothing else will say why: a missing rule list, a bad key, a transport it does not know.
                V2pnCoreWatch.NoteCoreError(check.Error);
                V2pnCoreWatch.NoteProblem(reason);
                await UpdateFunc(true, reason);
                return null;
            }
            return new(type, context.IsTunEnabled,
                context.Node.ConfigType != EConfigType.Custom || context.Node.DisplayLog,
                context.Node.Port, await File.ReadAllBytesAsync(path));
        }
        finally
        {
            V2pnPreparedCore.Remove(path);
        }
    }

    public async Task<EV2pnCoreLoad> LoadCore(CoreConfigContext? mainContext, CoreConfigContext? preContext)
        => await PrepareAsync(mainContext, preContext) is { } plan ? await LoadPreparedAsync(plan) : EV2pnCoreLoad.ConfigFailed;

    internal async Task<EV2pnCoreLoad> LoadPreparedAsync(V2pnPreparedConnection plan)
    {
        await _lifecycle.WaitAsync();
        try
        {
            return await LoadCoreLockedAsync(plan);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    private async Task<EV2pnCoreLoad> LoadCoreLockedAsync(V2pnPreparedConnection plan)
    {
        await UpdateFunc(false, plan.Summary);
        await UpdateFunc(false, $"{Utils.GetRuntimeInfo()}");
        await UpdateFunc(false, string.Format(ResUI.StartService, DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss")));
        _active = null;
        if (_verified?.Scope != plan.Scope)
        {
            _verified = null;
        }
        var oldCoreGone = await CoreStopLockedAsync();
        // V2pn: the stop waits until the process is gone, and a process that is gone holds no port, so the pause v2rayN
        // made here is kept only for a stop that was not confirmed (the port wait below then does the real waiting).
        // At the first start of a session there was nothing to stop, and it cost 100 ms.
        if (!oldCoreGone)
        {
            await Task.Delay(100);
        }

        // V2pn: with our core stopped, whatever answers on the local port is another program (often the original
        // v2rayN, which uses the same 10808). Our core then fails to listen, or listens beside it while local
        // traffic reaches the other client: V2pn looks connected through a server it does not control. Say so.
        var localPort = AppManager.Instance.GetLocalPort(EInboundProtocol.socks);
        if (!await PortFreeAsync(localPort, oldCoreGone))
        {
            // Starting anyway would point Windows at the other program's port and report its traffic as ours.
            var portBusy = string.Format(V2pnCoreWatch.OwnPortBusy
                ? ResUI.MsgV2pnOwnPortBusy : ResUI.MsgV2pnLocalPortBusy, localPort);
            V2pnCoreWatch.NoteProblem(portBusy, EV2pnFailureCause.PortBusy);
            await UpdateFunc(true, portBusy);
            return EV2pnCoreLoad.PortBusy;
        }

        await plan.Main.InstallAsync(Global.CoreConfigFileName);
        if (plan.Helper != null)
        {
            await plan.Helper.InstallAsync(Global.CorePreConfigFileName);
        }
        if (Utils.IsWindows() && plan.UsesTunnel)
        {
            await Task.Delay(100);
            await WindowsUtils.RemoveTunDevice();
        }

        // V2pn: in proxy mode the reload waits for the core to listen on its port, which also ends at once when it exits,
        // so the pause RunProcess makes to catch a core that exits at once is not needed there. The tunnel's helper is
        // started right after the main core and wants to know first.
        if (!await CoreStart(plan.Main, settle: plan.Main.Tunnel || plan.Helper != null))
        {
            return EV2pnCoreLoad.MainFailed;
        }

        await WaitForProxyPort(plan.Helper);
        if (!await CoreStartPreService(plan.Helper))
        {
            // The main core runs, but the connection the mode asked for does not: the caller stops it and says so
            // instead of showing a tunnel that is not there.
            return IsCoreAlive ? EV2pnCoreLoad.HelperFailed : EV2pnCoreLoad.MainFailed;
        }

        AppManager.Instance.RunningCoreType = plan.Helper?.Type ?? plan.Main.Type;
        _active = plan.Scope != null ? plan : null;

        if (_processService != null)
        {
            await UpdateFunc(true, plan.Summary);
        }
        return EV2pnCoreLoad.Started;
    }

    /// <summary>
    /// V2pn: waits until the local port is free after our core was stopped. The wait is the old one (about 3 s); if the
    /// port is still held then, Windows is asked who holds it: a core from V2pn's own bin folder (one that did not
    /// finish exiting, or one a lost reference left running) is stopped, since it serves nobody; any other program is
    /// named in the log and the port is reported busy.
    /// </summary>
    private async Task<bool> PortFreeAsync(int port, bool oldCoreGone)
    {
        var folder = Utils.GetBinPath(string.Empty);
        var wait = await V2pnPortWait.WaitFreeAsync(port, folder,
            V2pnConnection.LocalPortBusy, V2pnPortOwner.Find,
            pid => _launched.TryGetValue(pid, out var start) && V2pnPortOwner.TryStopOwn(pid, port, folder, start), Task.Delay,
            message => Logging.SaveLog($"{message} (the stop of the old core {(oldCoreGone ? "was confirmed" : "was not confirmed")})"));
        V2pnCoreWatch.OwnPortBusy = !wait.Free && wait.Holder?.IsFrom(folder) == true;
        if (V2pnCoreWatch.OwnPortBusy)
        {
            V2pnHistory.Note("port-own");
        }
        if (wait.Free)
        {
            _launched.Clear();
            return true;
        }
        Logging.SaveLog(wait.Holder == null
            ? $"V2pn: local port {port} is held by another program (Windows did not say which); the core is not started"
            : $"V2pn: local port {port} is held by {wait.Holder.Describe()}; the core is not started");
        return false;
    }

    public async Task<ProcessService?> LoadCoreConfigSpeedtest(List<ServerTestItem> selecteds)
    {
        var coreType = selecteds.FirstOrDefault()?.CoreType == ECoreType.sing_box ? ECoreType.sing_box : ECoreType.Xray;
        var fileName = string.Format(Global.CoreSpeedtestConfigFileName, Utils.GetGuid(false));
        var configPath = Utils.GetBinConfigPath(fileName);
        var result = await CoreConfigHandler.GenerateClientSpeedtestConfig(_config, configPath, selecteds, coreType);
        await UpdateFunc(false, result.Msg);
        if (result.Success != true)
        {
            return null;
        }

        await UpdateFunc(false, string.Format(ResUI.StartService, DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss")));
        await UpdateFunc(false, configPath);

        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(coreType);
        return await RunProcess(coreInfo, fileName, true, false);
    }

    public async Task<ProcessService?> LoadCoreConfigSpeedtest(ServerTestItem testItem)
    {
        var node = await ConfigDbQuery.GetProfileItem(testItem.IndexId);
        if (node is null)
        {
            return null;
        }

        var fileName = string.Format(Global.CoreSpeedtestConfigFileName, Utils.GetGuid(false));
        var configPath = Utils.GetBinConfigPath(fileName);
        var (context, _) = await CoreConfigContextBuilder.Build(_config, node);
        var result = await CoreConfigHandler.GenerateClientSpeedtestConfig(_config, context, testItem, configPath);
        if (result.Success != true)
        {
            return null;
        }

        var coreType = context.RunCoreType;
        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(coreType);
        return await RunProcess(coreInfo, fileName, true, false);
    }

    /// <summary>V2pn: runs a whole config made for a ping (V2pnCustomPing.TestConfig); the caller stops it.</summary>
    public async Task<ProcessService?> LoadCoreConfigSpeedtestCustom(ECoreType coreType, string configText)
    {
        var fileName = string.Format(Global.CoreSpeedtestConfigFileName, Utils.GetGuid(false));
        await File.WriteAllTextAsync(Utils.GetBinConfigPath(fileName), configText);
        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(coreType);
        return await RunProcess(coreInfo, fileName, false, false);
    }

    /// <summary>V2pn: the start runs the tunnel (VPN mode), in the main core or in its helper.</summary>
    public static bool UsesTunnel(CoreConfigContext? mainContext, CoreConfigContext? preContext) =>
        mainContext?.IsTunEnabled == true || preContext?.IsTunEnabled == true;

    // V2pn: how long a started core gets to take connections on its port, and the look after it does.
    private static readonly TimeSpan CoreUpLimit = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan CoreUpGrace = TimeSpan.FromMilliseconds(150);

    /// <summary>
    /// V2pn: the main core of a start in proxy mode is up. v2rayN paused a whole second after the start before it looked
    /// at the core again. The core is up once its local port takes connections (0.1-0.3 s after the start; a core that
    /// exits meanwhile ends the wait), and one more short look catches a core that exits as it starts its other parts.
    /// A config of the person's own may listen elsewhere: it gets the old second. True when the core is alive after it.
    /// </summary>
    public async Task<bool> WaitUntilUpAsync()
    {
        var port = AppManager.Instance.GetLocalPort(EInboundProtocol.socks);
        if (await V2pnLoopback.WaitListeningAsync(port, CoreUpLimit, () => !IsCoreAlive))
        {
            await Task.Delay(CoreUpGrace);
        }
        return IsCoreAlive;
    }

    public async Task CoreStop()
    {
        await _lifecycle.WaitAsync();
        try
        {
            _active = null;
            _verified = null;
            await CoreStopLockedAsync();
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <summary>
    /// V2pn: stops the main core and the helper and waits for both to be gone. Each process is held in a local for the
    /// whole stop: the field is cleared only when it still names that process, so a process that was started meanwhile
    /// is never disposed by a stop that began before it. True when both are confirmed gone.
    /// </summary>
    private async Task<bool> CoreStopLockedAsync()
    {
        var gone = true;
        try
        {
            if (_linuxSudo)
            {
                await CoreAdminManager.Instance.KillProcessAsLinuxSudo();
                _linuxSudo = false;
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            gone = false;
        }

        var main = _processService;
        if (main != null)
        {
            gone &= await StopOneAsync(main);
            if (ReferenceEquals(_processService, main))
            {
                _processService = null;
            }
        }

        var pre = _processPreService;
        if (pre != null)
        {
            gone &= await StopOneAsync(pre);
            if (ReferenceEquals(_processPreService, pre))
            {
                _processPreService = null;
            }
        }
        return gone;
    }

    private static async Task<bool> StopOneAsync(ProcessService process)
    {
        var gone = false;
        var pid = 0;
        try
        {
            pid = process.Id;
            gone = await process.StopAsync();
            if (!gone)
            {
                Logging.SaveLog($"V2pn: the core (pid {pid}) was still running 3 s after it was told to stop");
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        finally
        {
            process.Dispose();
        }
        return gone;
    }

    #region Private

    private void RememberLaunch(ProcessService service)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        try
        {
            using var process = Process.GetProcessById(service.Id);
            if (!service.HasExited)
            {
                _launched[service.Id] = process.StartTime.ToUniversalTime();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(RememberLaunch), ex);
        }
    }

    private async Task<bool> CoreStart(V2pnPreparedCore context, bool settle = true)
    {
        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(context.Type);

        var proc = await RunProcess(coreInfo, Global.CoreConfigFileName, context.DisplayLog, true, context.Tunnel, settle);
        if (proc is null)
        {
            return false;
        }
        _processService = proc;
        RememberLaunch(proc);
        proc.ExitedUnexpectedly += code => OnCoreExited(proc, code); // V2pn
        return true;
    }

    // V2pn: reported once, and only for a process that is still the current one.
    private void OnCoreExited(ProcessService proc, int exitCode)
    {
        if (proc.StopRequested || (!ReferenceEquals(proc, _processService) && !ReferenceEquals(proc, _processPreService)))
        {
            return;
        }
        Logging.SaveLog($"V2pn: the core exited on its own, exit code {exitCode}");
        V2pnCoreWatch.LastExitCode = exitCode;
        V2pnCoreWatch.CoreExited.Publish(exitCode);
    }

    private async Task<bool> CoreStartPreService(V2pnPreparedCore? preContext)
    {
        if (preContext is null)
        {
            return true;
        }

        if (_processService is not { HasExited: false })
        {
            await UpdateFunc(true, ResUI.FailedToRunCore);
            return false;
        }

        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(preContext.Type);
        var proc = await RunProcess(coreInfo, Global.CorePreConfigFileName, true, true, preContext.Tunnel);
        if (proc is null)
        {
            return false;
        }

        _processPreService = proc;
        RememberLaunch(proc);
        proc.ExitedUnexpectedly += code => OnCoreExited(proc, code); // V2pn
        return true;
    }

    private async Task UpdateFunc(bool notify, string msg)
    {
        await _updateFunc?.Invoke(notify, msg);
    }

    private static async Task WaitForProxyPort(V2pnPreparedCore? preContext)
    {
        if (preContext is null)
        {
            return;
        }
        if (!preContext.Tunnel)
        {
            return;
        }

        using var rootCts = new CancellationTokenSource(Global.LocalFetch);
        var rootToken = rootCts.Token;

        var port = preContext.Port;
        // SOCKS5 client greeting: VER=5, NMETHODS=1, METHOD=0x00 (no auth)
        ReadOnlyMemory<byte> greeting = new byte[] { 0x05, 0x01, 0x00 };
        var buf = new byte[2];

        while (!rootToken.IsCancellationRequested)
        {
            using var tcp = new TcpClient();
            using var attemptCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(rootToken, attemptCts.Token);
            var linkedToken = linkedCts.Token;
            try
            {
                await tcp.ConnectAsync(Global.Loopback, port, linkedToken);
                var stream = tcp.GetStream();

                await stream.WriteAsync(greeting, linkedToken);

                var read = await stream.ReadAsync(buf.AsMemory(0, 2), linkedToken);

                // Server selection: VER=5, METHOD=0x00 — proxy is fully ready
                if (read == 2 && buf[0] == 0x05)
                {
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                if (!rootToken.IsCancellationRequested)
                {
                    continue;
                }
                Logging.SaveLog($"WaitForProxyPort Timeout waiting for proxy port {port} to be ready.");
                return;
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionRefused)
            {
                // Connection refused, proxy not ready yet, wait 50ms before retrying
                try
                {
                    await Task.Delay(50, rootToken);
                }
                catch (OperationCanceledException)
                {
                    Logging.SaveLog($"WaitForProxyPort Timeout waiting for proxy port {port} to be ready.");
                    return;
                }
            }
            catch
            {
                // Ignore other exceptions and continue
            }
        }
    }

    #endregion Private

    #region Process

    /// <summary>
    ///     Decides whether a core launch must be elevated on non-Windows platforms.
    ///     The TUN state comes from the immutable <see cref="CoreConfigContext" /> snapshot that
    ///     generated the config, never from the live mutable config: the generated config and the
    ///     launch mode must always agree, even if TUN is toggled while a reload is in flight.
    /// </summary>
    public static bool ShouldRunAsSudo(bool isTunLaunch, ECoreType? coreType, bool isNonWindows)
    {
        return isTunLaunch
            && coreType is ECoreType.sing_box or ECoreType.mihomo or ECoreType.Xray
            && isNonWindows;
    }

    private async Task<ProcessService?> RunProcess(CoreInfo? coreInfo, string configPath, bool displayLog, bool mayNeedSudo, bool isTunLaunch = false,
        bool settle = true)
    {
        var fileName = CoreInfoManager.Instance.GetCoreExecFile(coreInfo, out var msg);
        if (fileName.IsNullOrEmpty())
        {
            // V2pn: mayNeedSudo marks the connection's own cores; speed-test cores are not the connection.
            if (mayNeedSudo)
            {
                V2pnCoreWatch.NoteProblem(msg);
            }
            await UpdateFunc(true, msg);
            return null;
        }

        try
        {
            if (mayNeedSudo
                && ShouldRunAsSudo(isTunLaunch, coreInfo.CoreType, Utils.IsNonWindows()))
            {
                _linuxSudo = true;
                await CoreAdminManager.Instance.Init(_config, _updateFunc);
                return await CoreAdminManager.Instance.RunProcessAsLinuxSudo(fileName, coreInfo, configPath);
            }

            return await RunProcessNormal(fileName, coreInfo, configPath, displayLog, settle);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            if (mayNeedSudo)
            {
                V2pnCoreWatch.NoteProblem(ex.Message); // V2pn
                V2pnCoreWatch.NoteCoreError((ex as CoreExitedAtOnceException)?.Error);
            }
            await UpdateFunc(mayNeedSudo, ex.Message);
            return null;
        }
    }

    /// <param name="settle">Pause 100 ms and fail when the process is gone by then; false when the caller watches for that itself.</param>
    private async Task<ProcessService?> RunProcessNormal(string fileName, CoreInfo? coreInfo, string configPath, bool displayLog, bool settle = true)
    {
        var environmentVars = new Dictionary<string, string>();
        foreach (var kv in coreInfo.Environment)
        {
            environmentVars[kv.Key] = string.Format(kv.Value, coreInfo.AbsolutePath ? Utils.GetBinConfigPath(configPath).AppendQuotes() : configPath);
        }

        var procService = new ProcessService(
            fileName: fileName,
            arguments: string.Format(coreInfo.Arguments, coreInfo.AbsolutePath ? Utils.GetBinConfigPath(configPath).AppendQuotes() : configPath),
            workingDirectory: Utils.GetBinConfigPath(),
            displayLog: displayLog,
            redirectInput: false,
            environmentVars: environmentVars,
            updateFunc: _updateFunc
        );

        await procService.StartAsync();

        if (settle)
        {
            await Task.Delay(100);
        }

        if (procService is null or { HasExited: true })
        {
            // V2pn: it said why on its way out; read that before the process is let go. A core that refuses its
            // config is often gone within these 100 ms, and "failed to run the core" was all that remained.
            V2pnCoreError? said = null;
            if (procService != null)
            {
                await procService.DrainOutputAsync(OutputDrain);
                said = V2pnCoreError.Read(procService.OutputTail);
                // Nobody else holds it: without this its handles lived until a garbage collection.
                procService.Dispose();
            }
            throw new CoreExitedAtOnceException(ResUI.FailedToRunCore, said);
        }
        AddProcessJob(procService.Handle);

        return procService;
    }

    private void AddProcessJob(nint processHandle)
    {
        if (Utils.IsWindows())
        {
            _processJob ??= new();
            try
            {
                _processJob?.AddProcess(processHandle);
            }
            catch { }
        }
    }

    #endregion Process
}
