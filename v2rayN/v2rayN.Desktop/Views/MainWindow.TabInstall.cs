using Avalonia.Automation;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.ViewModels;

namespace v2rayN.Desktop.Views;

// A provider's own tab, installed by the button on a provider's or V2pn's site (v2pn://add?partner=<id>[&url=…]): the
// question with the size and the rights (TabInstallView), then the tab opens, with the link's subscription in it or with its
// sign-in. And the tab's menu in the title bar: its version, a new one, deleting it.
public partial class MainWindow
{
    /// <summary>
    /// A link that names a provider. False when it is an ordinary subscription after all (a provider V2pn does not list, or one
    /// with colours and no tab): the caller asks about it as about any other.
    /// </summary>
    private async Task<bool> AskToInstallTabAsync(V2pnAddLink link)
    {
        if (link.Partner == null)
        {
            return false;
        }
        var known = link.HasSubscription
                    && (await ConfigDbQuery.SubItems() ?? []).Any(s => string.Equals(s.Url?.Trim(), link.SubscriptionUrl.Trim(), StringComparison.Ordinal));
        using var closed = new CancellationTokenSource();
        Task<V2pnTabOffer> Ask(CancellationToken token) => Task.Run(() => V2pnPartners.Instance.OfferTabAsync(link.Partner, link.SubscriptionUrl, token), token);
        var offer = Ask(closed.Token);
        // Usually the answer is here before a window could be: no flash of "looking" then.
        await Task.WhenAny(offer, Task.Delay(400));
        if (offer.IsCompletedSuccessfully)
        {
            var result = offer.Result;
            if (link.HasSubscription && result.State is V2pnTabOfferState.Unknown or V2pnTabOfferState.Expired or V2pnTabOfferState.NoTab)
            {
                return false;
            }
            if (result is { State: V2pnTabOfferState.Ready, Installed: true, Listing: { } here } && (known || !link.HasSubscription))
            {
                // The button pressed again: there is nothing to ask.
                OpenTab(here.Id);
                return true;
            }
        }
        // Another question may be open over the window: this one comes after it.
        while (IsDialogOpen())
        {
            await Task.Delay(300);
        }
        var view = new TabInstallView(link, offer, Ask, known);
        var answer = await ShowPopupAsync(view);
        await closed.CancelAsync();
        switch (answer as TabInstallAnswer?)
        {
            case TabInstallAnswer.Ordinary:
                return false;
            case TabInstallAnswer.SubscriptionOnly:
                await AddSubscriptionLinksAsync([link.SubscriptionUrl]);
                break;
            case TabInstallAnswer.Installed or TabInstallAnswer.AddToTab:
                OpenTab(link.Partner);
                if (OnboardingShown)
                {
                    // The provider's tab is what the walkthrough leads to: servers and a way to connect.
                    await FinishOnboardingAsync(connect: false);
                }
                var name = V2pnPartners.Instance.Get(link.Partner)?.Name ?? link.Name ?? link.Partner;
                ShowToast(ToastKind.Success, string.Format(answer is TabInstallAnswer.Installed ? L.InstallDone : L.SubAddedToTab, name));
                if (link.HasSubscription)
                {
                    await AddToTabAsync(link.SubscriptionUrl);
                }
                break;
        }
        return true;
    }

    private void OpenTab(string partnerId)
    {
        V2pnEdition.Instance.Open(partnerId);
        // The title bar follows V2pnPartners through a post; the window does not wait for it.
        Editions.Update();
    }

    /// <summary>The subscription of the open provider's tab: added, downloaded, and the tab shows it.</summary>
    private async Task AddToTabAsync(string url)
    {
        if (ViewModel == null || await V2pnSubs.AddSubscriptionAsync(_config, url) is not (var item, _))
        {
            ShowToast(ToastKind.Error, L.LoginAddFailed);
            return;
        }
        await ViewModel.ProfilesViewModel.RefreshSubscriptions();
        _tabStaleServers = true;
        PushTabNow();
        await UpdateAddedSubscriptionAsync(item.Id);
        _tabStaleServers = true;
        PushTabNow();
    }

    // ---- the tab's menu ----

    // The one shown last.
    private MenuFlyout? _tabMenu;

    private void ShowTabMenu(Control target, string partnerId, PlacementMode placement)
    {
        if (V2pnPartners.Instance.Get(partnerId) is not { } partner)
        {
            return;
        }
        var size = L.FileSize(partner.Listing.Zip.Size);
        var flyout = _tabMenu = new MenuFlyout { Placement = placement };
        // Words, not a command: nothing answers the pointer, and a screen reader still reads them.
        flyout.Items.Add(new MenuItem
        {
            Header = new TextBlock
            {
                Classes = { "muted" },
                Text = partner.Pack.Tab?.Version is { } version ? string.Format(L.TabMenuVersion, version, size) : string.Format(L.TabMenuSize, size),
            },
            IsHitTestVisible = false,
            Focusable = false,
        });
        if (!V2pnPartners.Instance.IsDebug(partnerId))
        {
            flyout.Items.Add(Item(V2pnPartners.Instance.HasWaitingTab(partnerId) ? L.TabMenuUpdateHere : L.TabMenuUpdate, () => UpdateTabAsync(partner), "SemiIconRefresh"));
        }
        flyout.Items.Add(new Separator());
        flyout.Items.Add(Item(L.TabMenuDelete, () => AskToRemoveTabAsync(partner), "SemiIconDeleteStroked", danger: true));
        flyout.ShowAt(target, placement == PlacementMode.Pointer);
    }

    private bool _tabUpdating;

    private async Task UpdateTabAsync(V2pnPartner partner)
    {
        if (_tabUpdating)
        {
            return;
        }
        _tabUpdating = true;
        try
        {
            var result = await Task.Run(() => V2pnPartners.Instance.UpdateTabAsync(partner.Id));
            Editions.Update();
            ShowToast(result switch
            {
                V2pnTabUpdate.Updated => ToastKind.Success,
                V2pnTabUpdate.Latest => ToastKind.Info,
                _ => ToastKind.Warning,
            }, string.Format(result switch
            {
                V2pnTabUpdate.Updated => L.TabUpdateDone,
                V2pnTabUpdate.Latest => L.TabUpdateLatest,
                _ => L.TabUpdateFailed,
            }, partner.Name));
        }
        finally
        {
            _tabUpdating = false;
        }
    }

    private async Task AskToRemoveTabAsync(V2pnPartner partner)
    {
        if (IsDialogOpen())
        {
            return;
        }
        var subs = (await ConfigDbQuery.SubItems() ?? []).Where(s => V2pnPartnerTrust.DomainAllowed(partner.Listing, s.Url)).ToList();
        var ids = subs.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var inUse = await ConfigDbQuery.GetProfileItem(_config.IndexId);
        var connected = CurrentState() != ProtectionState.Unprotected && inUse?.Subid != null && ids.Contains(inUse.Subid);
        // Past the year 9999 is a panel's "never", not a date.
        var until = subs.Select(s => SubInfoManager.Instance.Get(s.Id)?.Expire).FirstOrDefault(e => e is > 0 and <= 253_402_300_799);
        var view = new TabRemoveView(partner, subs.Count > 0,
            until is { } at && DateTimeOffset.FromUnixTimeSeconds(at) is var term && term > DateTimeOffset.Now ? term.LocalDateTime.ToString("d MMMM", CultureInfo.CurrentUICulture) : null,
            connected);
        if (await ShowPopupAsync(view) is not TabRemoveAnswer answer)
        {
            return;
        }
        if (answer == TabRemoveAnswer.Everything)
        {
            if (connected)
            {
                V2pnConnectionService.Instance.Disconnect();
            }
            foreach (var sub in subs)
            {
                await ConfigDbHandler.DeleteSubItem(sub.Id);
            }
        }
        await Task.Run(() => V2pnPartners.Instance.RemoveTabAsync(partner.Id));
        ForgetTab(partner.Id);
        Editions.Update();
        if (ViewModel != null)
        {
            await ViewModel.ProfilesViewModel.RefreshSubscriptions();
            // The servers of the subscriptions that went are still in the list otherwise.
            await ViewModel.ProfilesViewModel.RefreshServers();
        }
        ShowToast(ToastKind.Info, answer == TabRemoveAnswer.KeepSubscription && subs.Count > 0
            ? string.Format(L.RemoveTabDoneKept, SideSubRow.NameOf(subs[0]))
            : string.Format(L.RemoveTabDone, partner.Name));
    }
}
