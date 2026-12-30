namespace ServiceLib;

/// <summary>
/// V2pn: with the always-connected mode on, a V2pn that is gone without having been closed is started again. A program
/// cannot start itself after it was killed, so Windows does it: a scheduled task runs "V2pn.exe --revive" every minute.
/// That run looks at the trail V2pn leaves (<see cref="V2pnRunTrail"/>) and ends at once, without a window, unless the
/// last V2pn crashed, was killed or hung, or Windows was restarted since. V2pn closed by the person stays closed.
///
/// The same applies to a V2pn whose window stopped working: nothing outside can tell, so V2pn watches it itself and ends
/// (<see cref="WatchWindow"/>), and the task brings a new one.
/// </summary>
public static class V2pnRevive
{
    public const string TaskName = "V2pnRevive";
    public const string Arg = "--revive";

    private static readonly string Tag = nameof(V2pnRevive);
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static volatile bool _armed;

    /// <summary>The task is in place: V2pn may end itself, it will be back within a minute.</summary>
    public static bool Armed => _armed;

    /// <summary>For the run the task made: whether V2pn has to be started now.</summary>
    /// <param name="instanceName">The name of the event that a running V2pn holds.</param>
    public static bool ShouldStart(string instanceName)
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }
        try
        {
            if (EventWaitHandle.TryOpenExisting(instanceName, out var running))
            {
                running.Dispose();
                return false;
            }
        }
        catch (UnauthorizedAccessException)
        {
            // It runs, with rights this run does not have.
            return false;
        }
        // An update replaces the program's files just now, and starts V2pn itself afterwards.
        if (UpdaterRuns())
        {
            return false;
        }
        AppManager.ChooseDataFolder();
        return V2pnRunTrail.EndedByAccident();
    }

    private static bool UpdaterRuns()
    {
        var running = Process.GetProcessesByName("AmazTool");
        foreach (var process in running)
        {
            process.Dispose();
        }
        return running.Length > 0;
    }

    /// <summary>
    /// Puts the task in place when the mode is on and removes it when it is off. Runs schtasks: not for the window's thread.
    /// A task made with administrator rights cannot be changed without them; it is left, and its runs end by themselves
    /// when the mode is off (the trail says so).
    /// </summary>
    public static async Task SyncAsync(Config config)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        await Gate.WaitAsync();
        try
        {
            V2pnRunTrail.Guard(V2pnAlwaysOn.On(config));
            var exe = Utils.GetExePath();
            var admin = Utils.IsAdministrator();
            var wanted = V2pnAlwaysOn.On(config) && !V2pnAutostart.IsThrowawayCopy(exe);
            var (code, xml) = V2pnAutostart.Schtasks("/Query", "/TN", TaskName, "/XML");
            var exists = code == 0;
            if (!wanted)
            {
                _armed = false;
                if (exists && IsFor(xml, exe))
                {
                    V2pnAutostart.Schtasks("/Delete", "/TN", TaskName, "/F");
                    Logging.SaveLog("V2pn always on: the task that brings V2pn back is removed");
                }
                return;
            }
            if (!exists || !IsCurrent(xml, exe, admin))
            {
                Create(exe, admin);
                (code, xml) = V2pnAutostart.Schtasks("/Query", "/TN", TaskName, "/XML");
                Logging.SaveLog(code == 0 && IsCurrent(xml, exe, admin)
                    ? "V2pn always on: Windows starts V2pn again within a minute if it crashes"
                    : "V2pn always on: the task that brings V2pn back could not be created");
            }
            _armed = code == 0 && IsCurrent(xml, exe, admin);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(Tag, ex);
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>
    /// Holds the task back while V2pn is replaced: a run of V2pn.exe in that moment would keep its file from being replaced.
    /// The next start of V2pn, or <see cref="SyncAsync"/> when nothing was replaced, turns it on again.
    /// </summary>
    public static async Task SuspendAsync()
    {
        if (!OperatingSystem.IsWindows() || !_armed)
        {
            return;
        }
        await Gate.WaitAsync();
        try
        {
            _armed = false;
            await Task.Run(() => V2pnAutostart.Schtasks("/Change", "/TN", TaskName, "/DISABLE"));
        }
        finally
        {
            Gate.Release();
        }
    }

    // The program by a mark in the description, not by its path: schtasks prints in the console's code page, and a user
    // name in Cyrillic comes back as something else.
    private static string Mark(string exe) => $"[{Utils.GetMd5(exe.ToLowerInvariant())}]";

    internal static bool IsFor(string xml, string exe) => xml.Contains(Mark(exe), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The task is this copy's, turned on, as <see cref="TaskXml"/> writes it now. A V2pn that runs as administrator (VPN
    /// mode needs it) must come back as administrator too.
    /// </summary>
    internal static bool IsCurrent(string xml, string exe, bool admin) =>
        IsFor(xml, exe) && xml.Contains(Arg) && xml.Contains("<Interval>PT1M</Interval>")
        && (!admin || xml.Contains("HighestAvailable"))
        && !Regex.IsMatch(xml, @"<Settings>.*<Enabled>false</Enabled>.*</Settings>", RegexOptions.Singleline);

    /// <summary>
    /// Every minute, from a moment long past and without an end. "IgnoreNew": a V2pn that this task started is its running
    /// instance, and while it runs Windows does not start another, so then the check costs nothing at all.
    /// </summary>
    internal static string TaskXml(string exe, bool admin)
    {
        static string E(string? text) => System.Security.SecurityElement.Escape(text ?? string.Empty);
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Starts V2pn again if it crashed. Made by the "Always connected" mode of V2pn, removed with it. {Mark(exe)}</Description>
              </RegistrationInfo>
              <Triggers>
                <TimeTrigger>
                  <Repetition>
                    <Interval>PT1M</Interval>
                    <StopAtDurationEnd>false</StopAtDurationEnd>
                  </Repetition>
                  <StartBoundary>2026-01-01T00:00:00</StartBoundary>
                  <Enabled>true</Enabled>
                </TimeTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>{(admin ? "HighestAvailable" : "LeastPrivilege")}</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <Enabled>true</Enabled>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>4</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{E(exe)}</Command>
                  <Arguments>{Arg}</Arguments>
                  <WorkingDirectory>{E(Path.GetDirectoryName(exe))}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    [SupportedOSPlatform("windows")]
    private static void Create(string exe, bool admin)
    {
        var file = Utils.GetTempPath($"{Utils.GetGuid(false)}.xml");
        try
        {
            File.WriteAllText(file, TaskXml(exe, admin), Encoding.Unicode);
            V2pnAutostart.Schtasks("/Create", "/TN", TaskName, "/XML", file, "/F");
        }
        finally
        {
            File.Delete(file);
        }
    }

    #region The window

    private static readonly TimeSpan WindowLook = TimeSpan.FromSeconds(15);

    /// <summary>Looks in a row without an answer from the window's thread that make a hang: five minutes.</summary>
    internal const int WindowMisses = 20;

    private static int _watching;

    /// <summary>
    /// Watches the window's thread from a thread of its own while the mode is on. Everything V2pn does to a connection goes
    /// through that thread at some point, so a V2pn whose window hangs keeps nothing connected and does not even crash.
    /// Looks are counted, not time: a computer that slept for hours made one look late, not hundreds.
    /// </summary>
    public static void WatchWindow(Func<bool> keeping, Action<Action> post)
    {
        if (!OperatingSystem.IsWindows() || Interlocked.Exchange(ref _watching, 1) != 0)
        {
            return;
        }
        var thread = new Thread(() =>
        {
            var answered = 1;
            var misses = 0;
            while (true)
            {
                Thread.Sleep(WindowLook);
                if (!_armed || !keeping() || Debugger.IsAttached)
                {
                    // Nothing is asked of the window while there is nothing to keep.
                    misses = 0;
                    Interlocked.Exchange(ref answered, 1);
                }
                else if (Interlocked.Exchange(ref answered, 0) == 1)
                {
                    misses = 0;
                    try
                    {
                        post(() => Interlocked.Exchange(ref answered, 1));
                    }
                    catch (Exception)
                    {
                        // The window's thread is closing.
                        return;
                    }
                }
                else if (++misses >= WindowMisses)
                {
                    Logging.SaveLog("V2pn always on: the window has not answered for five minutes; V2pn ends itself and Windows starts it again");
                    V2pnRunTrail.MarkFaulted("the window stopped answering");
                    NLog.LogManager.Flush(TimeSpan.FromSeconds(2));
                    Process.GetCurrentProcess().Kill();
                }
            }
        })
        { IsBackground = true, Name = "V2pn window watch" };
        thread.Start();
    }

    #endregion The window
}
