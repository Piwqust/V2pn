namespace ServiceLib.ViewModels;

public partial class CheckUpdateViewModel : MyReactiveObject
{
    private const string _geo = "GeoFiles";
    private readonly ECoreType _v2rayN = ECoreType.v2rayN;
    private static readonly string _tag = "CheckUpdateViewModel";

    public EventChannel<RxVoid> ReloadRequested { get; } = new();

    public BulkObservableCollection<CheckUpdateModel> CheckUpdateModels { get; } = [];
    public ReactiveCommand<RxVoid, RxVoid> CheckUpdateCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> CheckOnlyCmd { get; }

    [Reactive] public partial bool EnableUpdateViaProxy { get; set; }

    public CheckUpdateViewModel()
    {
        _config = ConfigTextHandler.Config;

        CheckUpdateCmd = ReactiveCommand.CreateFromTask(CheckUpdate);
        CheckUpdateCmd.ThrownExceptions.Subscribe(ex =>
        {
            Logging.SaveLog(_tag, ex);
            _ = UpdateView(_v2rayN, ex.Message);
        });

        CheckOnlyCmd = ReactiveCommand.CreateFromTask(CheckOnly);
        CheckOnlyCmd.ThrownExceptions.Subscribe(ex =>
        {
            Logging.SaveLog(_tag, ex);
            _ = UpdateView(_v2rayN, ex.Message);
        });

        EnableUpdateViaProxy = _config.CheckUpdateItem.UpdateViaProxy;

        this.WhenAnyValue(x => x.EnableUpdateViaProxy)
            .Subscribe(c => _ = OnUpdateViaProxyChanged());

        AppEvents.HasUpdateNotified
         .AsObservable()
         .ObserveOn(RxSchedulers.MainThreadScheduler)
         .Subscribe(bl => RefreshCheckUpdateItems(bl));

        RefreshCheckUpdateItems(true);
    }

    private void RefreshCheckUpdateItems(bool hasUpdate)
    {
        if (!hasUpdate)
        {
            return;
        }

        var models = CoreInfoManager.Instance.GetCheckUpdateCoreTypes()
                        .Select(t => GetCheckUpdateModel(t))
                        .ToList();

        models.Add(GetGeoFileCheckUpdateModel());

        CheckUpdateModels.ReplaceRange(models);
    }

    private CheckUpdateModel GetCheckUpdateModel(ECoreType coreType)
    {
        if (coreType == _v2rayN && !CoreInfoManager.Instance.IsCheckUpdateSupported(_v2rayN))
        {
            return new()
            {
                IsSelected = false,
                IsCheckPreRelease = false,
                ShowCheckPreRelease = false,
                CoreType = coreType,
                IsGeoFile = false,
                Remarks = ResUI.menuCheckUpdate + $" ({ResUI.MsgNotSupport})",
            };
        }

        AppManager.Instance.LastCheckUpdateResults.TryGetValue(coreType, out var lastResult);
        return new()
        {
            IsSelected = _config.CheckUpdateItem.SelectedCoreTypes?.Contains(coreType.ToString()) ?? true,
            IsCheckPreRelease = _config.CheckUpdateItem.CheckPreReleaseCoreTypes?.Contains(coreType.ToString()) ?? false,
            ShowCheckPreRelease = CoreInfoManager.Instance.GetCheckPreRelease(coreType, true),
            CoreType = coreType,
            IsGeoFile = false,
            Remarks = lastResult ?? ResUI.menuCheckUpdate,
        };
    }

    private CheckUpdateModel GetGeoFileCheckUpdateModel()
    {
        return new()
        {
            IsSelected = _config.CheckUpdateItem.SelectedCoreTypes?.Contains(_geo) ?? true,
            IsCheckPreRelease = false,
            ShowCheckPreRelease = false,
            CoreType = null,
            IsGeoFile = true,
            Remarks = ResUI.menuCheckUpdate,
        };
    }

    private async Task OnUpdateViaProxyChanged()
    {
        if (_config.CheckUpdateItem.UpdateViaProxy == EnableUpdateViaProxy)
        {
            return;
        }
        _config.CheckUpdateItem.UpdateViaProxy = EnableUpdateViaProxy;
        await SaveSelectedCoreTypes();
    }

    private async Task SaveSelectedCoreTypes()
    {
        _config.CheckUpdateItem.SelectedCoreTypes =
            CheckUpdateModels.Where(t => t.IsSelected == true)
                            .Select(t => t.CoreTypeForStorage)
                            .ToList();

        _config.CheckUpdateItem.CheckPreReleaseCoreTypes =
           CheckUpdateModels.Where(t => t.IsCheckPreRelease == true)
                           .Select(t => t.CoreTypeForStorage)
                           .ToList();

        await ConfigTextHandler.SaveConfig();
    }

    private readonly record struct Selection(ECoreType? CoreType, bool IsGeoFile, bool IsCheckPreRelease);

    // Freeze the selection on the window thread. A periodic refresh can replace the rows during a download.
    private Selection[] SelectedUpdates() => CheckUpdateModels.Where(x => x.IsSelected == true)
        .Select(x => new Selection(x.CoreType, x.IsGeoFile, x.IsCheckPreRelease)).Reverse().ToArray();

    private async Task CheckOnly()
    {
        var selected = SelectedUpdates();
        await SaveSelectedCoreTypes();
        await Task.Run(() => CheckOnlyTask(selected));
    }

    private async Task CheckUpdate()
    {
        var selected = SelectedUpdates();
        await SaveSelectedCoreTypes();
        await Task.Run(() => CheckUpdateTask(selected));
    }

    private async Task CheckOnlyTask(Selection[] selected)
    {
        foreach (var item in selected)
        {
            await UpdateView(item.CoreType, "...");

            if (item.IsGeoFile || item.CoreType == null)
            {
                await UpdateView(item.CoreType, ResUI.menuCheckOnly + $" ({ResUI.MsgNotSupport})");
                continue;
            }

            using var downloadService = await DownloadService.CreateDownloadServiceWithCheck(EnableUpdateViaProxy);
            var updateService = new UpdateService(downloadService, _config, async (success, msg) => await Task.CompletedTask);
            var result = await updateService.CheckHasUpdateOnly(item.CoreType.Value, item.IsCheckPreRelease);
            if (result.Success && result.Version != null)
            {
                await UpdateView(item.CoreType, string.Format(ResUI.MsgCheckUpdateHasNewVersion, item.CoreType, result.Version));
            }
            else
            {
                await UpdateView(item.CoreType, result.Msg);
            }
        }
    }

    private async Task CheckUpdateTask(Selection[] selected)
    {
        if (V2pnWorkGuard.Active)
        {
            NoticeManager.Instance.SendMessageAndEnqueue(V2pnWorkGuard.Warning);
            return;
        }
        var batch = new CoreUpdateBatch { Rejected = RejectDownload };
        foreach (var item in selected)
        {
            await UpdateView(item.CoreType, "...");
            try
            {
                if (item.IsGeoFile)
                {
                    batch.GeoChanged = await CheckUpdateGeo();
                }
                else if (item.CoreType == _v2rayN)
                {
                    if (!CoreInfoManager.Instance.IsCheckUpdateSupported(_v2rayN))
                    {
                        await UpdateView(_v2rayN, ResUI.MsgNotSupport);
                        continue;
                    }
                    await CheckUpdateN(batch, item.IsCheckPreRelease);
                }
                else if (item.CoreType is { } type)
                {
                    await CheckUpdateCore(batch, type, item.IsCheckPreRelease);
                }
            }
            catch (Exception ex)
            {
                // A failed check must not discard the verified downloads of the other selected cores.
                Logging.SaveLog(_tag, ex);
                await UpdateView(item.CoreType, ex.Message);
            }
        }

        await batch.ValidateAsync(ValidateDownload);
        if (V2pnWorkGuard.Active)
        {
            NoticeManager.Instance.SendMessageAndEnqueue(V2pnWorkGuard.Warning);
            return;
        }
        var installed = new List<string>();
        await batch.ApplyAsync(CoreManager.Instance.CoreStop, async (type, path) =>
        {
            if (await UpgradeCore(type, path)) installed.Add(path);
        }, () => ReloadRequested.Publish(), V2pnWorkGuard.WarnIfActive);
        // The batch holds the downloads read-only through installation, including the asynchronous stop.
        foreach (var path in installed)
        {
            try { File.Delete(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Logging.SaveLog(_tag, ex); }
        }
        if (batch.GuiArchive is { } fileName)
        {
            await UpgradeN(fileName);
        }
    }

    private async Task<bool> CheckUpdateGeo()
    {
        var bin = Utils.GetBinPath("");
        var before = CoreUpdateBatch.GeoHashes(bin);
        using var downloadService = await DownloadService.CreateDownloadServiceWithCheck(EnableUpdateViaProxy);
        string? failure = null;
        downloadService.Error += (_, args) => failure = args.GetException().Message;
        await new UpdateService(downloadService, _config, (success, msg) =>
            success ? Task.CompletedTask : UpdateView(null, msg)).UpdateGeoFileAll();
        var changed = CoreUpdateBatch.ListsChanged(before, bin);
        await UpdateView(null, !changed && failure != null ? failure : string.Format(ResUI.MsgDownloadGeoFileSuccessfully, "geo"));
        return changed;
    }

    private async Task CheckUpdateN(CoreUpdateBatch batch, bool preRelease)
    {
        Task UpdateUi(bool success, string msg)
        {
            if (success)
            {
                batch.GuiArchive = msg;
            }
            return UpdateView(_v2rayN, success ? ResUI.OperationSuccess : msg);
        }
        using var downloadService = await DownloadService.CreateDownloadServiceWithCheck(EnableUpdateViaProxy);
        await new UpdateService(downloadService, _config, UpdateUi).CheckUpdateGuiN(preRelease);
    }

    private async Task CheckUpdateCore(CoreUpdateBatch batch, ECoreType type, bool preRelease)
    {
        Task UpdateUi(bool success, string msg)
        {
            return UpdateView(type, success ? ResUI.MsgDownloadV2rayCoreSuccessfully : msg);
        }
        using var downloadService = await DownloadService.CreateDownloadServiceWithCheck(EnableUpdateViaProxy);
        await new UpdateService(downloadService, _config, UpdateUi).CheckUpdateCore(type, preRelease,
            verifiedArchive: (path, digest) => batch.OnCoreDownload(type, true, path, digest));
    }

    private async Task UpgradeN(string fileName)
    {
        try
        {
            if (!Utils.UpgradeAppExists(out var upgradeFileName))
            {
                await UpdateView(_v2rayN, ResUI.UpgradeAppNotExistTip);
                NoticeManager.Instance.SendMessageAndEnqueue(ResUI.UpgradeAppNotExistTip);
                Logging.SaveLog("UpgradeApp does not exist");
                return;
            }

            // Applying the core batch may have taken a while. Check again before exiting the app.
            if (V2pnWorkGuard.WarnIfActive()) return;
            var id = ProcUtils.ProcessStart(upgradeFileName, fileName, Utils.StartupPath());
            if (id > 0)
            {
                await AppManager.Instance.AppExitAsync(true);
            }
        }
        catch (Exception ex)
        {
            await UpdateView(_v2rayN, ex.Message);
        }
    }

    private async Task<bool> ValidateDownload(ECoreType type, string archive)
    {
        if (!V2pnCorePreflight.Supported(type)) return true;
        var folder = Directory.CreateTempSubdirectory("v2pn-core-test-");
        try
        {
            var names = CoreInfoManager.Instance.GetCoreInfo(type)?.CoreExes?.Select(Utils.GetExeName).ToArray() ?? [];
            await Task.Run(() => V2pnCoreInstaller.Install(type,archive,folder.FullName,names));
            var exe = names.Select(n => Path.Combine(folder.FullName,n)).First(File.Exists);
            if (await V2pnCorePreflight.CheckVersionAsync(type, exe))
            {
                if (!await Task.Run(() => CoreUpdateBatch.AlreadyInstalled(folder.FullName, Utils.GetBinPath("", type.ToString()), names)))
                    return true;
                await UpdateView(type, string.Format(ResUI.IsLatestCore, type, string.Empty).Replace("  ", " "));
                return false;
            }
        }
        catch (Exception ex) { Logging.SaveLog(_tag,ex); }
        finally
        {
            try { folder.Delete(true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        await RejectDownload(type);
        return false;
    }

    private Task RejectDownload(ECoreType type)
    {
        V2pnHistory.Note("rejected");
        return UpdateView(type, ResUI.OperationFailed);
    }

    private async Task<bool> UpgradeCore(ECoreType type, string fileName)
    {
        try
        {
            var names = CoreInfoManager.Instance.GetCoreInfo(type)?.CoreExes?.Select(Utils.GetExeName).ToArray() ?? [];
            V2pnCoreInstaller.Install(type, fileName, Utils.GetBinPath("", type.ToString()), names);
            await UpdateView(type, ResUI.MsgUpdateV2rayCoreSuccessfully);

            return true;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            await UpdateView(type, ex.Message);
            return false;
        }
    }

    private async Task UpdateView(ECoreType? coreType, string msg)
    {
        var item = new CheckUpdateModel()
        {
            CoreType = coreType,
            IsGeoFile = coreType == null,
            Remarks = msg,
        };

        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            _ = UpdateViewResult(item);
        });
        await Task.CompletedTask;
    }

    public async Task UpdateViewResult(CheckUpdateModel model)
    {
        var found = CheckUpdateModels.FirstOrDefault(t => t.CoreType == model.CoreType && t.IsGeoFile == model.IsGeoFile);
        if (found == null)
        {
            return;
        }
        found.Remarks = model.Remarks;
        await Task.CompletedTask;
    }
}
