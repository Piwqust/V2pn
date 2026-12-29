using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using ServiceLib;

namespace AmazTool;

/// <summary>
/// V2pn: the whole update, start to finish: wait for V2pn to close, install the package with
/// <see cref="Installer"/>, start V2pn and watch for startup failures. A successful rollback
/// restarts the previous version. A failed update leaves failed.txt to prevent automatic retries.
///
/// On a Mac this program must not run from inside the bundle it replaces: a .NET single-file program
/// reads the parts it loads late (System.IO.Pipes for starting V2pn) from its own path, at the offsets
/// of its own build, and after the swap that path is the new version's file. Every Mac copy up to
/// 1.8.0 runs it from the bundle; from 1.8.1 on V2pn starts a copy from outside and passes the bundle
/// as the root (docs/V2PN-RELEASES.md, "The Mac's updater").
/// </summary>
internal static partial class InstallFlow
{
    private const string FailedMarker = "failed.txt";

    // A version that dies within this time of starting is taken back.
    private static readonly TimeSpan Probation = TimeSpan.FromSeconds(12);

    private static StreamWriter? _logFile;

    /// <param name="root">The app to replace; by default the one this program runs from.</param>
    public static void Run(string zip, int? appPid, string? root = null, TextWriter? reply = null, bool standalone = false)
    {
        var workDir = Path.GetDirectoryName(Path.GetFullPath(zip)) ?? Utils.StartupPath();
        OpenLog(workDir);
        if (root != null && !Directory.Exists(root))
        {
            Log($"There is no app at {root}.");
            return;
        }
        var installer = new Installer(root ?? Installer.InstallRoot(Utils.StartupPath()), Log);
        var version = Path.GetFileNameWithoutExtension(zip).Replace("V2pn-", string.Empty);
        Log(root == null ? $"Installing {zip}" : $"Installing {zip} into {root}");

        if (!File.Exists(zip))
        {
            Log(Resx.Resource.UpgradeFileNotFound);
            RestartIfStopped(installer);
            return;
        }

        if (OperatingSystem.IsWindows() && reply == null && !standalone &&
            File.Exists(Path.Combine(installer.Root, "guiConfigs", "guiNConfig.json")))
        {
            Log("A configured Windows client must request a guarded update.");
            RestartIfStopped(installer);
            return;
        }
        using var lease = AcquireLease(installer);
        if (lease == null)
        {
            Log("An update is already running or the app directory is not writable.");
            return;
        }
        var staged = false;
        try
        {
            // Held open with writing shut out from the check to the end of unpacking: what is checked is what is installed.
            using (var package = new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var platform = OperatingSystem.IsWindows() ? OSPlatform.Windows : OperatingSystem.IsMacOS() ? OSPlatform.OSX : OSPlatform.Linux;
                if (PackageCheck.Verify(package, zip, version, InstalledVersion(installer), platform,
                        RuntimeInformation.ProcessArchitecture, PackageCheck.Keys) is { } refused)
                {
                    throw new InvalidDataException(refused);
                }
                installer.Stage(package);
            }
            staged = true;
            if (OperatingSystem.IsWindows() && (reply != null || standalone))
            {
                RunGuarded(installer, appPid!.Value, reply, workDir, zip, version);
                return;
            }
            WaitForApp(appPid, installer);
            installer.Swap();
        }
        catch (Exception ex)
        {
            Log($"{Resx.Resource.FailedUpgrade} {ex}");
            Fail(workDir, version, installer, staged ? "swap" : "stage", ex.GetType().Name);
            return;
        }

        Log(Resx.Resource.Restartv2rayN);
        Process? app;
        try
        {
            app = Start(installer);
        }
        catch (Exception ex)
        {
            Log($"The new version did not start: {ex.Message}");
            app = null;
        }
        using var started = app;
        var exitCode = app != null && app.WaitForExit((int)Probation.TotalMilliseconds) ? app.ExitCode : (int?)null;
        var died = app == null || IsFailedExit(exitCode);
        if (died && app != null)
        {
            // Unless it handed over to another copy of itself (a restart as administrator).
            Thread.Sleep(1500);
            died = !AppIsRunning(installer);
        }
        if (died)
        {
            Log(app == null ? "Rolling back." : $"The new version exited after starting (code {app.ExitCode}). Rolling back.");
            try
            {
                installer.Rollback();
            }
            catch (Exception ex)
            {
                Log($"Rollback failed: {ex}");
            }
            Fail(workDir, version, installer, "start", app == null ? "not_started" : $"exit_{app.ExitCode}");
            return;
        }

        installer.Commit();
        TryDelete(zip);
        Log("Done.");
    }

    private static FileStream? AcquireLease(Installer installer)
    {
        try
        {
            return new FileStream(installer.Work + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
                FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static void Fail(string workDir, string version, Installer installer, string stage, string code,
        V2pnUpdatePlan? previous = null)
    {
        try
        {
            // The version, then the step and a short code for the opt-in report (V2pnUpdateReport). The app that reads
            // it is the one this AmazTool came with (the version put back), so both know this layout.
            File.WriteAllText(Path.Combine(workDir, FailedMarker), $"{version}\n{stage}\n{code}\n");
        }
        catch (Exception ex)
        {
            Log($"Could not write {FailedMarker}: {ex.Message}");
        }
        if (installer.RecoveryRequired)
        {
            Log("Update backup retained for recovery.");
            return;
        }
        installer.DeleteWork();
        RestartIfStopped(installer, previous);
    }

    internal static bool IsFailedExit(int? code) => code.HasValue && code.Value != 0;

    private static void RestartIfStopped(Installer installer, V2pnUpdatePlan? previous = null)
    {
        try
        {
            if (!AppIsRunning(installer))
            {
                using var app = Start(installer);
                if (previous is { Connected: true } && app != null)
                {
                    var timer = Stopwatch.StartNew();
                    var restored = UpdateTrial.Healthy(true, () => app.HasExited,
                        timeout => UpdateTrial.Probe(installer, previous, app.Id, timeout),
                        () => timer.Elapsed, Thread.Sleep);
                    Log(restored ? "Previous connection restored." : "Previous version restored, connection unconfirmed.");
                }
            }
        }
        catch (Exception ex)
        {
            Log($"Could not start V2pn: {ex.Message}");
        }
    }

    private static string? InstalledVersion(Installer installer)
    {
        var exe = installer.AppExecutable();
        if (OperatingSystem.IsWindows())
        {
            return FileVersionInfo.GetVersionInfo(exe).ProductVersion;
        }
        if (!OperatingSystem.IsMacOS())
        {
            return null;
        }
        var plist = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(exe)!, "..", "Info.plist"));
        using var reader = XmlReader.Create(plist, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });
        var properties = XDocument.Load(reader).Root?.Element("dict");
        return properties?.Elements("key").FirstOrDefault(key => key.Value == "CFBundleShortVersionString")
            ?.ElementsAfterSelf().FirstOrDefault(e => e.Name == "string")?.Value;
    }

    private static Process? Start(Installer installer, string? trial = null)
    {
        var exe = installer.AppExecutable();
        var info = new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            UseShellExecute = false,
        };
        if (trial != null) info.Environment[V2pnUpdatePlan.TrialVariable] = trial;
        return Process.Start(info);
    }

    private static bool AppIsRunning(Installer installer)
    {
        try
        {
            var exe = installer.AppExecutable();
            foreach (var process in Process.GetProcessesByName(Utils.V2rayN))
            {
                if (string.Equals(ProcessPath(process), exe, Utils.GetPathComparison()))
                {
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            Log($"Could not list processes: {ex.Message}");
        }
        return false;
    }

    /// <summary>
    /// Where a process runs from. On Windows this also answers for a copy running as
    /// administrator, which Process.MainModule refuses to describe to a normal process.
    /// </summary>
    internal static string? ProcessPath(Process process)
    {
        try
        {
            if (!OperatingSystem.IsWindows())
            {
                return process.MainModule?.FileName;
            }
            const uint QueryLimitedInformation = 0x1000;
            var handle = OpenProcess(QueryLimitedInformation, false, (uint)process.Id);
            if (handle == IntPtr.Zero)
            {
                return null;
            }
            try
            {
                var buffer = new char[1024];
                var size = (uint)buffer.Length;
                return QueryFullProcessImageNameW(handle, 0, buffer, ref size) ? new string(buffer, 0, (int)size) : null;
            }
            finally
            {
                CloseHandle(handle);
            }
        }
        catch
        {
            return null;
        }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, [System.Runtime.InteropServices.Out] char[] name, ref uint size);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    /// <summary>V2pn closes itself after starting this program; anything left of it is stopped.</summary>
    private static void WaitForApp(int? pid, Installer installer)
    {
        Log(Resx.Resource.TryTerminateProcess);
        try
        {
            if (pid is > 0)
            {
                using var app = Process.GetProcessById(pid.Value);
                if (IsInstalledApp(app, installer) && !app.WaitForExit(30_000) && IsInstalledApp(app, installer))
                {
                    app.Kill();
                    app.WaitForExit(5_000);
                }
            }
        }
        catch (ArgumentException)
        {
            // Already gone.
        }
        catch (Exception ex)
        {
            Log(Resx.Resource.FailedTerminateProcess + ex.Message);
        }

        try
        {
            foreach (var process in Process.GetProcessesByName(Utils.V2rayN))
            {
                using (process)
                {
                    if (IsInstalledApp(process, installer))
                    {
                        process.Kill();
                        process.WaitForExit(5_000);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // Access may be denied without admin rights.
            Log(Resx.Resource.FailedTerminateProcess + ex.Message);
        }
        // Lets the system release the files of a process that has just ended.
        Thread.Sleep(500);
    }

    private static bool IsInstalledApp(Process process, Installer installer) =>
        string.Equals(process.ProcessName, Utils.V2rayN, Utils.GetPathComparison())
        && string.Equals(ProcessPath(process), installer.AppExecutable(), Utils.GetPathComparison());

    private static void OpenLog(string workDir)
    {
        try
        {
            Directory.CreateDirectory(workDir);
            _logFile = new StreamWriter(Path.Combine(workDir, "update.log"), append: false) { AutoFlush = true };
        }
        catch
        {
            _logFile = null;
        }
    }

    private static void Log(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}";
        Console.WriteLine(line);
        try
        {
            _logFile?.WriteLine(line);
        }
        catch
        {
            // The log is a convenience; the update goes on without it.
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex)
        {
            Log($"Could not delete {file}: {ex.Message}");
        }
    }
}
