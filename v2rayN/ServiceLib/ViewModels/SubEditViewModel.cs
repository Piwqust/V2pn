using System.Globalization;

namespace ServiceLib.ViewModels;

internal static class EditorNumbers
{
    // Both custom-server and subscription editors historically accept zero as "disabled".
    internal static bool TryPort(string? text, out int? port)
    {
        port = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ||
            value is < 0 or > 65535) return false;
        port = value;
        return true;
    }
}

public partial class SubEditViewModel : MyReactiveObject, ICloseable
{
    private readonly Func<SubItem, SubscriptionChoices?, Task<int>> _save;

    public event EventHandler? RequestClose;

    [Reactive]
    public partial SubItem SelectedSource { get; set; }

    // Keep the editable row current for the provider panel and the unsaved-changes prompt.
    private void Edit<T>(T current, T next, Action<SubItem, T> assign,
        [System.Runtime.CompilerServices.CallerMemberName] string property = "")
    {
        if (EqualityComparer<T>.Default.Equals(current, next)) return;
        assign(SelectedSource, next);
        this.RaisePropertyChanged(property);
    }

    public string Remarks
    {
        get => SelectedSource.Remarks;
        set => Edit(Remarks, value, static (item, next) => item.Remarks = next);
    }

    public string Url
    {
        get => SelectedSource.Url;
        set => Edit(Url, value, static (item, next) => item.Url = next);
    }

    public string MoreUrl
    {
        get => SelectedSource.MoreUrl;
        set => Edit(MoreUrl, value, static (item, next) => item.MoreUrl = next);
    }

    public bool Enabled
    {
        get => SelectedSource.Enabled;
        set => Edit(Enabled, value, static (item, next) => item.Enabled = next);
    }

    public string UserAgent
    {
        get => SelectedSource.UserAgent;
        set => Edit(UserAgent, value, static (item, next) => item.UserAgent = next);
    }

    public string? RequestHeaders
    {
        get => SelectedSource.RequestHeaders;
        set => Edit(RequestHeaders, value, static (item, next) => item.RequestHeaders = next);
    }

    public string? Filter
    {
        get => SelectedSource.Filter;
        set => Edit(Filter, value, static (item, next) => item.Filter = next);
    }

    public string? ConvertTarget
    {
        get => SelectedSource.ConvertTarget;
        set => Edit(ConvertTarget, value, static (item, next) => item.ConvertTarget = next);
    }

    public string? Memo
    {
        get => SelectedSource.Memo;
        set => Edit(Memo, value, static (item, next) => item.Memo = next);
    }

    public string? PreResolver
    {
        get => SelectedSource.PreResolver;
        set => Edit(PreResolver, value, static (item, next) => item.PreResolver = next);
    }

    [Reactive]
    public partial string? SortText { get; set; }

    [Reactive]
    public partial string? PreSocksPortText { get; set; }

    [Reactive]
    public partial string? AutoUpdateIntervalText { get; set; }

    [Reactive]
    public partial string CustomCoreType { get; set; }

    [Reactive]
    public partial string PrevProfile { get; set; }

    [Reactive]
    public partial string NextProfile { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> SelectPrevProfileCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SelectNextProfileCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SaveCmd { get; }

    public SubEditViewModel(SubItem subItem) : this(subItem, SubInfoManager.Instance.SaveEditAsync)
    {
    }

    internal SubEditViewModel(SubItem subItem, Func<SubItem, SubscriptionChoices?, Task<int>> save)
    {
        _config = ConfigTextHandler.Config;
        _save = save;

        SelectPrevProfileCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            var profileItem = await SelectProfileAsync();
            if (profileItem != null)
            {
                PrevProfile = profileItem.Remarks;
            }
        });
        SelectNextProfileCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            var profileItem = await SelectProfileAsync();
            if (profileItem != null)
            {
                NextProfile = profileItem.Remarks;
            }
        });
        SaveCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            if (await TrySaveAsync())
            {
                RequestClose?.Invoke(this, EventArgs.Empty);
            }
        });

        SelectedSource = JsonUtils.DeepCopy(subItem);
        SortText = SelectedSource.Sort.ToString(CultureInfo.InvariantCulture);
        PreSocksPortText = SelectedSource.PreSocksPort?.ToString(CultureInfo.InvariantCulture);
        AutoUpdateIntervalText = SelectedSource.AutoUpdateInterval.ToString(CultureInfo.InvariantCulture);
        CustomCoreType = SelectedSource.CustomCoreType?.ToString() ?? string.Empty;
        PrevProfile = SelectedSource.PrevProfile;
        NextProfile = SelectedSource.NextProfile;
    }

    // Both desktop forms need the outcome before they can close or move to the next subscription.
    // Both rows are committed together before the UI can leave this draft or schedule a reload.
    public async Task<bool> TrySaveAsync(SubscriptionChoices? choices = null)
    {
        var remarks = SelectedSource.Remarks;
        if (remarks.IsNullOrEmpty())
        {
            NoticeManager.Instance.Enqueue(ResUI.PleaseFillRemarks);
            return false;
        }

        var url = SelectedSource.Url;
        if (url.IsNotEmpty())
        {
            var uri = Utils.TryUri(url);
            if (uri == null)
            {
                NoticeManager.Instance.Enqueue(ResUI.InvalidUrlTip);
                return false;
            }
            //Do not allow http protocol
            if (url.StartsWith(Global.HttpProtocol) && !Utils.IsPrivateNetwork(uri.IdnHost))
            {
                NoticeManager.Instance.Enqueue(ResUI.InsecureUrlProtocol);
                //return;
            }
        }

        if (!HttpRequestHeadersHelper.TryParse(SelectedSource.RequestHeaders, out _))
        {
            NoticeManager.Instance.Enqueue(ResUI.SubRequestHeadersInvalid);
            return false;
        }

        var ru = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
        if (!EditorNumbers.TryPort(PreSocksPortText, out var port))
        {
            NoticeManager.Instance.Enqueue(ResUI.FillCorrectServerPort);
            return false;
        }
        if (!int.TryParse(string.IsNullOrWhiteSpace(AutoUpdateIntervalText) ? "0" : AutoUpdateIntervalText,
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var interval) || interval < 0)
        {
            NoticeManager.Instance.Enqueue(ru ? "Интервал обновления укажите целым числом минут от 0."
                : "Enter an update interval in whole minutes, zero or greater.");
            return false;
        }
        if (!int.TryParse(string.IsNullOrWhiteSpace(SortText) ? "0" : SortText,
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var sort))
        {
            NoticeManager.Instance.Enqueue(ru ? "Укажите целое число для сортировки." : "Enter a whole number for sort order.");
            return false;
        }
        SelectedSource.Sort = sort;
        SelectedSource.AutoUpdateInterval = interval;
        SelectedSource.PreSocksPort = port;
        SelectedSource.CustomCoreType = Enum.TryParse<ECoreType>(CustomCoreType, out var coreType) ? coreType : null;
        SelectedSource.PrevProfile = PrevProfile;
        SelectedSource.NextProfile = NextProfile;

        var draft = JsonUtils.DeepCopy(SelectedSource);
        if (await _save(draft, choices) != 0)
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
            return false;
        }
        SelectedSource.Id = draft.Id;
        SelectedSource.UpdateTime = draft.UpdateTime;
        SelectedSource.Sort = draft.Sort;
        NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
        return true;
    }

    private async Task<ProfileItem?> SelectProfileAsync()
    {
        var profileSelectViewModel = new ProfilesSelectViewModel();
        profileSelectViewModel.SetConfigTypeFilter([EConfigType.Custom], exclude: true);
        var result = await AppManager.Instance.WindowDialog.ShowDialogAsync(profileSelectViewModel);
        if (result != true)
        {
            return null;
        }
        var profileItem = await profileSelectViewModel.GetProfileItem();
        return profileItem;
    }
}
