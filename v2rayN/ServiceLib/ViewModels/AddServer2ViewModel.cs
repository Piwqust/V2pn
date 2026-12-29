namespace ServiceLib.ViewModels;

public partial class AddServer2ViewModel : MyReactiveObject, ICloseable
{
    public event EventHandler? RequestClose;

    public Interaction<RxVoid, string?> BrowseConfigFileInteraction { get; } = new();

    [Reactive]
    public partial ProfileItem SelectedSource { get; set; }

    [Reactive]
    public partial string Remarks { get; set; }

    [Reactive]
    public partial string Address { get; private set; }

    [Reactive]
    public partial bool DisplayLog { get; set; }

    [Reactive]
    public partial string? PreSocksPortText { get; set; }

    [Reactive]
    private partial string? PendingFile { get; set; }

    [Reactive]
    public partial string? CoreType { get; set; }

    [Reactive]
    public partial bool IsSingboxEndpoint { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> BrowseServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> EditServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SaveServerCmd { get; }
    public bool IsModified { get; set; }

    private readonly ProfileItem _source;

    public AddServer2ViewModel(ProfileItem profileItem)
    {
        _config = ConfigTextHandler.Config;

        BrowseServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            var fileName = await BrowseConfigFileInteraction.HandleSafe(RxVoid.Default);
            if (fileName.IsNullOrEmpty())
            {
                return;
            }
            BrowseServer(fileName);
        });
        EditServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await EditServer();
        }, this.WhenAnyValue(vm => vm.PendingFile, vm => vm.Address,
            (pending, address) => pending == null && address.IsNotEmpty()));
        SaveServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await SaveServerAsync();
        });

        _source = profileItem;
        SelectedSource = JsonUtils.DeepCopy(profileItem);
        Remarks = SelectedSource.Remarks;
        Address = SelectedSource.Address;
        DisplayLog = SelectedSource.DisplayLog;
        PreSocksPortText = SelectedSource.PreSocksPort?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var coreStr = SelectedSource?.CoreType?.ToString();
        coreStr = coreStr.IsNullOrEmpty() ? Global.CoreTypes.FirstOrDefault() : coreStr;
        CoreType = coreStr;
        IsSingboxEndpoint = SelectedSource?.GetProtocolExtra()?.IsSingboxEndpoint ?? false;
    }

    private async Task SaveServerAsync()
    {
        if (await TrySaveAsync(static (item, import) => !import
                ? ConfigDbHandler.EditCustomServer(item)
                : item.ConfigType == EConfigType.Outbound
                    ? ConfigDbHandler.AddCustomOutboundServer(item, false)
                    : ConfigDbHandler.AddCustomServer(item, false)))
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
            RequestClose?.Invoke(this, EventArgs.Empty);
        }
    }

    internal async Task<bool> TrySaveAsync(Func<ProfileItem, bool, Task<int>> write)
    {
        if (string.IsNullOrWhiteSpace(Remarks))
        {
            NoticeManager.Instance.Enqueue(ResUI.PleaseFillRemarks);
            return false;
        }

        if (Address.IsNullOrEmpty())
        {
            NoticeManager.Instance.Enqueue(ResUI.FillServerAddressCustom);
            return false;
        }
        if (!EditorNumbers.TryPort(PreSocksPortText, out var port))
        {
            NoticeManager.Instance.Enqueue(ResUI.FillCorrectServerPort);
            return false;
        }
        // The import routines rewrite Address and assign an id. A failed operation must leave
        // the draft intact, including the original path so the user can retry.
        var item = JsonUtils.DeepCopy(SelectedSource);
        item.Remarks = Remarks;
        item.Address = PendingFile ?? Address;
        item.DisplayLog = DisplayLog;
        item.PreSocksPort = port;
        item.CoreType = CoreType.IsNullOrEmpty() ? null : Enum.Parse<ECoreType>(CoreType);
        item.SetProtocolExtra(item.GetProtocolExtra() with
        {
            IsSingboxEndpoint = IsSingboxEndpoint ? true : null,
        });

        if (await write(item, PendingFile != null) != 0)
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
            return false;
        }
        // The caller compares the id of the server it asked to add with the one in use, to start it when it is the first.
        _source.IndexId = item.IndexId;
        IsModified = true;
        return true;
    }

    internal void BrowseServer(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return;
        PendingFile = fileName;
        Address = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(Remarks)) Remarks = Path.GetFileNameWithoutExtension(fileName);
    }

    private async Task EditServer()
    {
        var address = SelectedSource.Address;
        if (address.IsNullOrEmpty())
        {
            NoticeManager.Instance.Enqueue(ResUI.FillServerAddressCustom);
            return;
        }

        address = Utils.GetConfigPath(address);
        if (File.Exists(address))
        {
            ProcUtils.ProcessStart(address);
        }
        else
        {
            NoticeManager.Instance.Enqueue(ResUI.FailedReadConfiguration);
        }
        await Task.CompletedTask;
    }
}
