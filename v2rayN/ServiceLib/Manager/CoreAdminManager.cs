using CliWrap;
using CliWrap.Buffered;

namespace ServiceLib.Manager;

public class CoreAdminManager
{
    private static readonly Lazy<CoreAdminManager> _instance = new(() => new());
    public static CoreAdminManager Instance => _instance.Value;
    private Config _config;
    private Func<bool, string, Task>? _updateFunc;
    private readonly ConcurrentDictionary<int, ProcessService> _linuxSudoProcesses = new();
    private const string _tag = "CoreAdminHandler";

    public async Task Init(Config config, Func<bool, string, Task> updateFunc)
    {
        if (_config != null)
        {
            return;
        }
        _config = config;
        _updateFunc = updateFunc;

        await Task.CompletedTask;
    }

    private async Task UpdateFunc(bool notify, string msg)
    {
        await _updateFunc?.Invoke(notify, msg);
    }

    public async Task<ProcessService?> RunProcessAsLinuxSudo(string fileName, CoreInfo coreInfo, string configPath)
    {
        // V2pn: sudo is started directly (V2pnSudo); a script written to V2pn's folder could be rewritten before it ran.
        var procService = new ProcessService(
            fileName: V2pnSudo.Sudo,
            arguments: V2pnSudo.RunArguments(fileName, string.Format(coreInfo.Arguments, Utils.GetBinConfigPath(configPath).AppendQuotes()), coreInfo.Environment),
            workingDirectory: Utils.GetBinConfigPath(),
            displayLog: true,
            redirectInput: true,
            environmentVars: null,
            updateFunc: _updateFunc
        );

        try
        {
            await procService.StartAsync(AppManager.Instance.LinuxSudoPwd);
            if (procService.HasExited)
            {
                throw new Exception(ResUI.FailedToRunCore);
            }
            _linuxSudoProcesses[procService.Id] = procService;
            return procService;
        }
        catch
        {
            procService.Dispose();
            throw;
        }
    }

    public async Task KillProcessAsLinuxSudo()
    {
        foreach (var (pid, process) in _linuxSudoProcesses.ToArray())
        {
            try
            {
                if (!process.HasExited)
                {
                    var shellFileName = Utils.IsMacOS() ? Global.KillAsSudoOSXShellFileName : Global.KillAsSudoLinuxShellFileName;
                    var result = await Cli.Wrap(V2pnSudo.Sudo)
                        .WithArguments(V2pnSudo.KillArguments(EmbedUtils.GetEmbedText(shellFileName), pid))
                        .WithStandardInputPipe(PipeSource.FromString(AppManager.Instance.LinuxSudoPwd + "\n"))
                        .ExecuteBufferedAsync();

                    await UpdateFunc(false, result.StandardOutput);
                }
                _linuxSudoProcesses.TryRemove(KeyValuePair.Create(pid, process));
            }
            catch (InvalidOperationException) when (process.IsDisposed)
            {
                _linuxSudoProcesses.TryRemove(KeyValuePair.Create(pid, process));
            }
            catch (Exception ex)
            {
                Logging.SaveLog(_tag, ex);
            }
        }
    }
}
