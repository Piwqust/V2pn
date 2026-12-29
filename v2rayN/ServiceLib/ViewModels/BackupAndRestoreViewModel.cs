namespace ServiceLib.ViewModels;

public partial class BackupAndRestoreViewModel : MyReactiveObject
{
    private readonly Config _settings;
    private readonly SemaphoreSlim _restoring = new(1, 1);
    public Func<Task<bool>>? ConfirmRestore { get; set; }
    private static string BackupFileName => $"backup_{DateTime.Now:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}.zip";

    public ReactiveCommand<RxVoid, RxVoid> RemoteBackupCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> RemoteRestoreCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> WebDavCheckCmd { get; }

    [Reactive]
    public partial string? Url { get; set; }

    [Reactive]
    public partial string? UserName { get; set; }

    [Reactive]
    public partial string? Password { get; set; }

    [Reactive]
    public partial string? DirName { get; set; }

    [Reactive]
    public partial string OperationMsg { get; set; } = string.Empty;

    public BackupAndRestoreViewModel() : this(ConfigTextHandler.Config)
    {
    }

    internal BackupAndRestoreViewModel(Config config)
    {
        _settings = config;

        WebDavCheckCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await WebDavCheck();
        });
        RemoteBackupCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await RemoteBackup();
        });
        RemoteRestoreCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await RemoteRestore();
        });

        Url = config.WebDavItem?.Url;
        UserName = config.WebDavItem?.UserName;
        Password = config.WebDavItem?.Password;
        DirName = config.WebDavItem?.DirName;
    }

    internal WebDavItem Snapshot() => new()
    {
        Url = Url?.Trim(), UserName = UserName, Password = Password, DirName = DirName?.Trim()
    };

    private void DisplayOperationMsg(string msg = "")
    {
        OperationMsg = msg;
    }

    private async Task WebDavCheck()
    {
        await VerifyAndSaveAsync(async settings =>
        {
            using var session = new WebDavManager(settings);
            return await session.CheckConnection() ? null : session.GetLastError();
        }, ConfigTextHandler.SaveConfig);
    }

    internal async Task VerifyAndSaveAsync(Func<WebDavItem, Task<string?>> verify, Func<Task<int>> save)
    {
        DisplayOperationMsg();
        var snapshot = Snapshot();
        if (await verify(snapshot) is { } error)
        {
            DisplayOperationMsg(error.IsNullOrEmpty() ? ResUI.OperationFailed : error);
            return;
        }
        var previous = _settings.WebDavItem;
        _settings.WebDavItem = snapshot;
        var saved = false;
        try
        {
            saved = await save() == 0;
        }
        finally
        {
            if (!saved && ReferenceEquals(_settings.WebDavItem, snapshot)) _settings.WebDavItem = previous;
            DisplayOperationMsg(saved ? ResUI.OperationSuccess : ResUI.OperationFailed);
        }
    }

    private async Task RemoteBackup()
    {
        DisplayOperationMsg();
        using var session = new WebDavManager(Snapshot());
        var fileName = Utils.GetBackupPath(BackupFileName);
        if (!await CreateZipFileFromDirectory(fileName))
        {
            DisplayOperationMsg(ResUI.OperationFailed);
            return;
        }
        DisplayOperationMsg(await session.PutFile(fileName) ? ResUI.OperationSuccess : session.GetLastError());
    }

    private async Task RemoteRestore()
    {
        DisplayOperationMsg();
        var fileName = Utils.GetTempPath(Utils.GetGuid());
        using var session = new WebDavManager(Snapshot());
        try
        {
            if (await session.GetRawFile(fileName)) await LocalRestore(fileName);
            else DisplayOperationMsg(session.GetLastError());
        }
        finally { Clean(() => File.Delete(fileName)); }
    }

    public async Task<bool> LocalBackup(string fileName)
    {
        DisplayOperationMsg();
        var result = await CreateZipFileFromDirectory(fileName);
        if (result)
        {
            DisplayOperationMsg(ResUI.OperationSuccess);
        }
        else
        {
            DisplayOperationMsg(ResUI.OperationFailed);
        }

        return result;
    }

    private static void Clean(Action cleanup)
    {
        try { cleanup(); }
        catch (Exception ex) { Logging.SaveLog("V2pn backup cleanup", ex); }
    }

    private bool CanRestore()
    {
        if (V2pnWorkGuard.Active) DisplayOperationMsg(V2pnWorkGuard.Warning);
        else if (V2pnBackups.Waiting) DisplayOperationMsg(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"
            ? "Сначала отмените запланированный откат в разделе «Откат»." : "Cancel the scheduled settings restore first.");
        else return true;
        return false;
    }

    public async Task LocalRestore(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || !await _restoring.WaitAsync(0)) return;
        var target = Utils.GetConfigPath();
        var stage = V2pnProfileArchive.NewStage(target);
        var keepFiles = false;
        try
        {
            DisplayOperationMsg();
            if (!CanRestore()) return;
            Directory.CreateDirectory(stage);
            await Task.Run(() => V2pnProfileArchive.Stage(fileName, stage, _settings));
            if (ConfirmRestore != null && !await ConfirmRestore()) return;
            if (!CanRestore()) return;
            if (!await CreateZipFileFromDirectory(Utils.GetBackupPath(BackupFileName)))
            {
                DisplayOperationMsg(ResUI.OperationFailed);
                return;
            }
            if (!CanRestore()) return;
            if (V2pnProfileArchive.HasLinkedFiles(stage, target))
            {
                DisplayOperationMsg(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"
                    ? "В папке guiConfigs есть файл-ссылка. Замените его обычным файлом и повторите."
                    : "A file in guiConfigs is a link. Replace it with a regular file and try again.");
                return;
            }
            await AppManager.Instance.AppExitAsync(false);
            await SQLiteHelper.Instance.DisposeDbConnectionAsync();
            try
            {
                V2pnProfileArchive.Commit(stage, target);
            }
            catch (Exception ex)
            {
                keepFiles = V2pnProfileArchive.HoldsOriginals(stage);
                Logging.SaveLog("V2pn profile restore", ex);
                Clean(() => V2pnProfileArchive.MarkFailed(target));
            }
            if (Utils.IsWindows()) ProcUtils.RebootAsAdmin(false);
            else if (Utils.UpgradeAppExists(out var upgradeFileName))
                _ = ProcUtils.ProcessStart(upgradeFileName, Global.RebootAs, Utils.StartupPath());
            AppManager.Instance.Shutdown(true);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("V2pn profile archive", ex);
            // A full disk or a locked file is no fault of the archive.
            DisplayOperationMsg(ex is IOException or UnauthorizedAccessException
                ? $"{ResUI.OperationFailed} {ex.Message}" : ResUI.LocalRestoreInvalidZipTips);
        }
        finally
        {
            if (!keepFiles && Directory.Exists(stage)) Clean(() => Directory.Delete(stage, true));
            _restoring.Release();
        }
    }

    private async Task<bool> CreateZipFileFromDirectory(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return false;
        DirectoryInfo? temp = null;
        try
        {
            var source = Utils.GetConfigPath();
            var relative = Path.GetRelativePath(source, fileName);
            if (!Path.IsPathRooted(relative) && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                return false;
            if (await ConfigTextHandler.SaveConfig() != 0) return false;
            temp = Directory.CreateTempSubdirectory("v2pn-save-");
            var folder = Path.Combine(temp.FullName, "guiConfigs");
            var dbPath = Path.Combine(folder, V2pnProfileArchive.Database);
            await Task.Run(() => V2pnProfileArchive.CopyFiles(source, folder));
            await SQLiteHelper.Instance.BackupToAsync(dbPath);
            await V2pnLocks.Instance.StripFromBackupAsync(dbPath);
            await Task.Run(() => V2pnProfileArchive.Publish(folder, fileName));
            return true;
        }
        catch (Exception ex)
        {
            Logging.SaveLog("V2pn backup", ex);
            return false;
        }
        finally { if (temp != null) Clean(() => temp.Delete(true)); }
    }
}
