namespace ServiceLib.Manager;

/// <summary>One snapshot of the subscription form. Unavailable switches leave the stored values alone.
/// A visible sort selector can explicitly return to the provider's order (null).</summary>
public sealed record SubscriptionChoices(bool? OwnAutoconnect = null, bool SetOrder = false,
    string? OwnSort = null, bool? PartnerConnectionOff = null, bool? ProviderRules = null)
{
    internal bool Apply(SubInfoItem info)
    {
        var old = (info.OwnAutoconnect, info.OwnSort, info.PartnerConnectionOff, info.ProviderRules);
        if (OwnAutoconnect is { } own) info.OwnAutoconnect = own;
        if (SetOrder) info.OwnSort = SubPanelHeaders.ParseSortType(OwnSort);
        if (PartnerConnectionOff is { } off) info.PartnerConnectionOff = off;
        if (ProviderRules is { } rules) info.ProviderRules = rules;
        return old != (info.OwnAutoconnect, info.OwnSort, info.PartnerConnectionOff, info.ProviderRules);
    }
}

/// <summary>
/// V2pn: the panel metadata of subscriptions (<see cref="SubInfoItem"/>), stored in its own table and
/// cached for the UI. Applied after every subscription download; it also names the subscription and
/// sets its update interval from the panel while the user has not chosen them.
/// </summary>
public sealed class SubInfoManager
{
    private static readonly Lazy<SubInfoManager> _instance = new(() => new());
    public static SubInfoManager Instance => _instance.Value;

    private static readonly string _tag = "SubInfoManager";

    // What ConfigDbHandler.AddSubItem(url) calls a subscription imported from a bare link.
    private const string ImportedName = "import_sub";

    private readonly ConcurrentDictionary<string, SubInfoItem> _items = new();
    private readonly object _loadLock = new();
    private Task? _load;
    private readonly SemaphoreSlim _writer = new(1, 1);
    private readonly Func<Action<SQLiteConnection>, Task> _transaction;

    public SubInfoManager() => _transaction = action => SQLiteHelper.Instance.RunInTransactionAsync(action);

    // Tests supply their own connection, schema and rows. Never open a profile through SQLiteHelper there.
    internal SubInfoManager(Func<Action<SQLiteConnection>, Task> transaction)
    {
        _transaction = transaction;
        _load = Task.CompletedTask;
    }

    /// <summary>Raised with the subscription id after its panel data changed. May come from any thread.</summary>
    public event Action<string>? Changed;

    /// <summary>One notification per commit even if it changed both transport and routing.</summary>
    public event Action<string>? ConnectionSettingsChanged;

    public SubInfoItem? Get(string? subId) =>
        subId.IsNotEmpty() && _items.TryGetValue(subId, out var info) ? info : null;

    /// <summary>Fills the cache once; later calls return the same task.</summary>
    public Task LoadAsync()
    {
        lock (_loadLock)
        {
            return _load ??= LoadCoreAsync();
        }
    }

    private async Task LoadCoreAsync()
    {
        try
        {
            SQLiteHelper.Instance.CreateTable<SubInfoItem>();
            var subIds = (await ConfigDbQuery.SubItems() ?? []).Select(t => t.Id).ToHashSet();
            foreach (var info in await SQLiteHelper.Instance.TableAsync<SubInfoItem>().ToListAsync())
            {
                // Rows of deleted subscriptions; v2rayN's delete does not know about this table.
                if (!subIds.Contains(info.Id))
                {
                    await SQLiteHelper.Instance.DeleteAsync(info);
                    continue;
                }
                _items[info.Id] = info;
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private static void Notify(Action<string>? handlers, string id)
    {
        if (handlers == null) return;
        foreach (Action<string> handler in handlers.GetInvocationList())
        {
            try { handler(id); }
            catch (Exception ex) { Logging.SaveLog(_tag, ex); }
        }
    }

    // A background panel update can finish while the editor is open. Read the current rows inside
    // the same SQLite transaction and publish a fresh cache object only after COMMIT has succeeded.
    private async Task<bool> WriteAsync(string id, Func<SQLiteConnection, SubInfoItem?, SubInfoItem?> edit)
    {
        await LoadAsync();
        await _writer.WaitAsync();
        SubInfoItem? updated = null;
        var connectionChanged = false;
        try
        {
            await _transaction(db =>
            {
                var existing = db.Find<SubInfoItem>(id);
                var oldSettings = (existing?.PartnerConnectionOff == true, existing?.ProviderRules == true);
                updated = edit(db, existing);
                if (updated == null) return;
                connectionChanged = oldSettings != (updated.PartnerConnectionOff, updated.ProviderRules);
                if (db.InsertOrReplace(updated, typeof(SubInfoItem)) != 1) throw new InvalidOperationException("Subscription metadata was not saved.");
            });
            if (updated == null) return false;
            _items[id] = updated;
        }
        finally { _writer.Release(); }
        Notify(Changed, id);
        if (connectionChanged) Notify(ConnectionSettingsChanged, id);
        return true;
    }

    internal async Task<int> SaveEditAsync(SubItem item, SubscriptionChoices? choices)
    {
        try
        {
            // A new subscription has no provider data. Keep the importer's id and sort allocation.
            if (item.Id.IsNullOrEmpty()) return await ConfigDbHandler.AddSubItem(item);
            await WriteAsync(item.Id, (db, info) =>
            {
                var current = db.Find<SubItem>(item.Id) ?? throw new InvalidOperationException("Subscription no longer exists.");
                item.UpdateTime = current.UpdateTime;
                if (db.Update(item, typeof(SubItem)) != 1) throw new InvalidOperationException("Subscription was not saved.");
                if (choices == null) return null;
                if (info == null) throw new InvalidOperationException("Subscription metadata no longer exists.");
                return choices.Apply(info) ? info : null;
            });
            return 0;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return -1;
        }
    }

    /// <summary>
    /// Stores what the panel sent with a download of <paramref name="item"/>. When the servers were
    /// imported, also takes the name and the update interval from the panel where the user has not set
    /// their own, and updates the latest stored subscription. No response headers leave it unchanged.
    /// The "#key: value" lines at the top of <paramref name="body"/> fill in what the headers did not say.
    /// </summary>
    public async Task ApplyAsync(Config config, SubItem item, IReadOnlyDictionary<string, string>? headers, bool imported, string? body = null)
    {
        if (headers == null || item.Id.IsNullOrEmpty())
        {
            return;
        }
        try
        {
            var panel = SubPanelHeaders.Parse(SubPanelHeaders.WithBody(headers, body));
            var notices = V2pnProviderConfigs.Notices(body) is { Count: > 0 } messages ? string.Join('\n', messages) : null;
            var hasProviderRules = V2pnProviderConfigs.Unpack(body) is { } unpacked
                && (unpacked.Servers.Any(t => t.Rules != null) || unpacked.Groups.Any(t => t.Rules != null));
            if (!await WriteAsync(item.Id, (db, existing) =>
            {
                var current = db.Find<SubItem>(item.Id);
                if (current == null || current.Url != item.Url) return null;
                var info = existing ?? new SubInfoItem { Id = item.Id };
                info.HasUserInfo = panel.HasUserInfo;
                info.Upload = panel.Upload;
                info.Download = panel.Download;
                info.Total = panel.Total;
                info.Expire = panel.Expire;
                info.UpdateIntervalHours = panel.UpdateIntervalHours;
                info.SupportUrl = panel.SupportUrl;
                info.WebPageUrl = panel.WebPageUrl;
                info.Announce = panel.Announce;
                info.PartnerUrl = null;
                info.AccountToken = panel.AccountToken;
                CopyCompat(panel, info);
                info.Notices = notices;
                info.HasProviderRules = hasProviderRules;
                info.ReceivedTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (imported && ApplyToSubscription(current, info, panel) && db.Update(current, typeof(SubItem)) != 1)
                    throw new InvalidOperationException("Subscription defaults were not saved.");
                return info;
            })) return;

            // A subscription new here may belong to a partner whose pack is not here yet. In the background: a slow
            // release page never holds up the update.
            _ = Task.Run(() => V2pnPartners.Instance.RefreshAsync());
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    /// <summary>
    /// The end of an update attempt: what happened and, when servers came, the time of the last usable list.
    /// The saved servers stay whatever the result.
    /// </summary>
    public async Task RecordAttemptAsync(string subId, EV2pnSubUpdateResult result, string? detail, string? expectedUrl = null)
    {
        if (subId.IsNullOrEmpty()) return;
        try
        {
            await WriteAsync(subId, (db, existing) =>
            {
                var current = db.Find<SubItem>(subId);
                if (current == null || (expectedUrl != null && current.Url != expectedUrl)) return null;
                var info = existing ?? new SubInfoItem { Id = subId };
                var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                info.LastAttemptTime = now;
                info.LastResult = result;
                info.FailedInRow = V2pnSubSchedule.CountFailures(info.FailedInRow, result);
                info.LastResultDetail = detail.IsNullOrEmpty() ? null : detail!.Length > 200 ? detail[..199] + "…" : detail;
                if (result == EV2pnSubUpdateResult.Ok)
                {
                    info.LastGoodTime = now;
                    // The UI compares timestamps even when two updates finish in the same second.
                    var time = Math.Max(now, current.UpdateTime + 1);
                    if (db.Execute("UPDATE SubItem SET UpdateTime = ? WHERE Id = ?", time, subId) != 1)
                        throw new InvalidOperationException("Subscription time was not saved.");
                }
                return info;
            });
        }
        catch (Exception ex) { Logging.SaveLog(_tag, ex); }
    }

    private async Task<bool> UpdateChoicesAsync(string subId, SubscriptionChoices choices)
    {
        try
        {
            return await WriteAsync(subId, (_, info) => info != null && choices.Apply(info) ? info : null);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return false;
        }
    }

    public Task SetOwnChoicesAsync(string subId, bool ownAutoconnect, string? ownSort) =>
        UpdateChoicesAsync(subId, new(ownAutoconnect, SetOrder: true, OwnSort: ownSort));

    public Task<bool> SetProviderRulesAsync(string subId, bool on) =>
        UpdateChoicesAsync(subId, new(ProviderRules: on));

    public Task<bool> SetPartnerConnectionOffAsync(string subId, bool off) =>
        UpdateChoicesAsync(subId, new(PartnerConnectionOff: off));

    /// <summary>The Happ, INCY and v2RayTun values of a response; the person's own choices on <paramref name="info"/> stay.</summary>
    public static void CopyCompat(SubPanelInfo panel, SubInfoItem info)
    {
        info.AnnounceUrl = panel.AnnounceUrl;
        info.InfoText = panel.InfoText;
        info.InfoTone = panel.InfoTone;
        info.InfoButtonText = panel.InfoButtonText;
        info.InfoButtonUrl = panel.InfoButtonUrl;
        info.ExpiryNotice = panel.ExpiryNotice switch { true => 1, false => -1, null => 0 };
        info.ExpiryText = panel.ExpiryText;
        info.ExpiryButtonText = panel.ExpiryButtonText;
        info.ExpiryButtonUrl = panel.ExpiryButtonUrl;
        info.Autoconnect = panel.Autoconnect;
        info.AutoconnectType = panel.AutoconnectType;
        info.SortType = panel.SortType;
        info.PingOnOpen = panel.PingOnOpen;
        info.PingType = panel.PingType;
        info.CheckUrl = panel.CheckUrl;
        info.UpdateOnOpen = panel.UpdateOnOpen;
        info.HideSettings = panel.HideSettings;
        info.HideUrl = panel.HideUrl;
    }

    /// <summary>Name and interval from the panel; true when <paramref name="item"/> changed.</summary>
    public static bool ApplyToSubscription(SubItem item, SubInfoItem info, SubPanelInfo panel)
    {
        var changed = false;
        var name = panel.Title ?? FallbackName(item.Url);
        if (name.IsNotEmpty())
        {
            if (IsPanelName(item, info) && item.Remarks != name)
            {
                item.Remarks = name;
                changed = true;
            }
            info.PanelName = name;
        }

        var minutes = panel.UpdateIntervalHours * 60;
        // The panel's interval fills an empty field once, and is followed while the field still holds it.
        // A 0 the user set after that means "never": scheduled updates are what drops connections, so it must stick.
        var untouched = item.AutoUpdateInterval <= 0 && info.PanelInterval <= 0;
        if (minutes > 0 && (untouched || item.AutoUpdateInterval == info.PanelInterval))
        {
            if (item.AutoUpdateInterval != minutes)
            {
                item.AutoUpdateInterval = minutes;
                changed = true;
            }
            info.PanelInterval = minutes;
        }
        return changed;
    }

    /// <summary>
    /// True while the subscription's name is not the user's own: empty, v2rayN's placeholder, the bare
    /// host of the link, or the name the panel gave last time.
    /// </summary>
    public static bool IsPanelName(SubItem item, SubInfoItem? info)
    {
        var remarks = item.Remarks?.Trim();
        return remarks.IsNullOrEmpty()
               || remarks == ImportedName
               || remarks == FallbackName(item.Url)
               || (info?.PanelName.IsNotEmpty() == true && remarks == info.PanelName);
    }

    /// <summary>The name to show until the panel names a subscription: the host of its link.</summary>
    public static string? FallbackName(string? url)
    {
        var host = Utils.TryUri(url?.Trim() ?? string.Empty)?.Host;
        return host.IsNullOrEmpty() ? null : host;
    }

    /// <summary>
    /// The name to show: the subscription's own, or the host of its link while the name is empty or v2rayN's
    /// placeholder. Null when there is neither.
    /// </summary>
    public static string? ReadableName(SubItem item)
    {
        var remarks = item.Remarks?.Trim();
        return remarks.IsNullOrEmpty() || remarks == ImportedName ? FallbackName(item.Url) : remarks;
    }

    /// <summary>
    /// A name for a subscription saved with an empty name field: what the panel said last, else the host.
    /// Either counts as the panel's, so the next update can replace it.
    /// </summary>
    public string? SuggestName(SubItem item) => Get(item.Id)?.PanelName ?? FallbackName(item.Url);
}
