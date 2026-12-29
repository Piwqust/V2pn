using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class MainWindow
{
    internal static async Task<bool> ConfirmRouteEditAsync(Config config)
    {
        if (V2pnWorkGuard.Active && !V2pnConnection.IsOff(config))
        {
            var ru = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
            if (await UI.ShowYesNo(ru
                ? "Включён режим непрерывной работы. Изменение правил может прервать соединения."
                : "Work protection is active. Changing these rules may interrupt connections.",
                ru ? "Применить" : "Apply") != ButtonResult.Yes) return false;
        }
        V2pnBackups.Capture();
        return true;
    }

    private sealed partial class RoutesHub
    {
        private void Apps()
        {
            _page.Children.Add(Hint(T("Чтобы отправить программу через сервер или задать срок, выберите «Проверка».",
                "Use Preview to route an app through the server or set a duration.")));
            var via = _config.UiItem.V2pnProxyApps ?? [];
            if (via.Count != 0)
            {
                _page.Children.Add(Title(L.SitesProxy));
                foreach (var app in via)
                {
                    _page.Children.Add(Row(ActionButton(T("Убрать", "Remove"), async () =>
                    {
                        if (!await ConfirmChangeAsync()) return;
                        V2pnBackups.Capture();
                        var before = V2pnRoutePlan.Snapshot(_config.UiItem, Preset ?? "", "");
                        _config.UiItem.V2pnProxyApps = via.Where(a => a != app).ToList();
                        await PersistRulesAsync(before, _config.UiItem.V2pnTemporaryRoutes);
                        Select(2);
                    }), Hint(app.Process)));
                }
                _page.Children.Add(new Border { Classes = { "hairline" } });
            }
            _page.Children.Add(Title(L.SitesDirect));
            _page.Children.Add(new AppRulesView(_config, async () =>
            {
                await _host.ApplyPresetRulesAsync(vpnOnly: true);
                if (via.Count != (_config.UiItem.V2pnProxyApps?.Count ?? 0)) Select(2);
            }, () => Tun, () => RoutingPresets.IsPreset(Preset), embedded: true));
        }

        private async Task PersistRulesAsync(V2pnRouteProfile before, List<V2pnTemporaryRoute>? timers)
        {
            try
            {
                if (await ConfigTextHandler.SaveConfig() != 0) throw new IOException("Unable to save routes.");
                await RoutingPresets.EnsureAsync(_config);
                if (_host.ViewModel?.StatusBarViewModel is { } status)
                {
                    await status.RefreshRoutingsMenu();
                    if (IsConnected(status) && RoutingPresets.IsPreset(Preset)) status.ReloadRequested.Publish();
                }
            }
            catch
            {
                V2pnRoutePlan.Restore(_config.UiItem, before);
                _config.UiItem.V2pnTemporaryRoutes = timers;
                await ConfigTextHandler.SaveConfig();
                await RoutingPresets.EnsureAsync(_config);
                throw;
            }
        }

        private void Profiles()
        {
            var ui = _config.UiItem;
            _page.Children.Add(Title(T("Рабочие профили", "Work profiles")));
            _page.Children.Add(Hint(T("Профиль хранит стандартный маршрут, блокировку рекламы и постоянные правила сайтов и программ. Сервер, режим VPN, закрепления, временные правила и LAN остаются прежними.",
                "Profiles store the preset, ad blocking and permanent site and app rules. They leave the server, VPN mode, pins, temporary rules and LAN unchanged.")));
            if (RoutingPresets.KindOf(Preset) is { } kind)
                _page.Children.Add(Hint(T("Текущий маршрут · ", "Current route · ") + RoutingPresets.Title(kind)));
            var name = Box(T("Название, например «Работа»", "Name, e.g. Work"));
            name.MaxLength = 48;
            _page.Children.Add(name);
            _page.Children.Add(Row(ActionButton(T("Сохранить текущие правила", "Save current rules"), async () =>
            {
                var value = name.Text?.Trim() ?? "";
                if (!RoutingPresets.IsPreset(Preset)) { Message(L.AppsOwnRules); return; }
                if (value.Length == 0 || value.Any(char.IsControl)) { Message(T("Укажите название.", "Enter a name.")); return; }
                var existing = ui.V2pnRouteProfiles ?? [];
                if (existing.Count >= 30 || existing.Any(p => p.Name.Equals(value, StringComparison.OrdinalIgnoreCase)))
                {
                    Message(T("Выберите другое имя или освободите место. Максимум 30 профилей.",
                        "Choose a unique name. You can keep up to 30 profiles."));
                    return;
                }
                await SaveProfilesAsync([.. existing, V2pnRoutePlan.Snapshot(ui, Preset!, value)]);
            }, true)));
            foreach (var profile in ui.V2pnRouteProfiles ?? [])
            {
                var label = RoutingPresets.KindOf(profile.Preset) is { } stored ? RoutingPresets.Title(stored) : "—";
                _page.Children.Add(new Border { Classes = { "hairline" } });
                _page.Children.Add(Title(profile.Name));
                _page.Children.Add(Hint(label + " · " + T($"Сайты {profile.Sites.Count} · Программы {profile.Proxy.Count + profile.Direct.Count}",
                    $"Sites {profile.Sites.Count} · Apps {profile.Proxy.Count + profile.Direct.Count}")));
                _page.Children.Add(Row(ActionButton(T("Применить", "Apply"), () => ApplyProfileAsync(profile)),
                    ActionButton(T("Удалить", "Delete"), async () =>
                    {
                        if (await UI.ShowYesNo(T($"Удалить профиль «{profile.Name}»?", $"Delete “{profile.Name}”?"),
                                T("Удалить", "Delete"), danger: true) == ButtonResult.Yes)
                            await SaveProfilesAsync((ui.V2pnRouteProfiles ?? []).Where(p => p != profile).ToList());
                    })));
            }
        }

        private async Task SaveProfilesAsync(List<V2pnRouteProfile> profiles)
        {
            V2pnBackups.Capture();
            var old = _config.UiItem.V2pnRouteProfiles;
            _config.UiItem.V2pnRouteProfiles = profiles;
            if (await ConfigTextHandler.SaveConfig() != 0)
            {
                _config.UiItem.V2pnRouteProfiles = old;
                throw new IOException("Unable to save profiles.");
            }
            Select(3);
        }

        private async Task ApplyProfileAsync(V2pnRouteProfile profile)
        {
            if (RoutingPresets.KindOf(profile.Preset) is not { } kind || !await ConfirmChangeAsync()) return;
            var ui = _config.UiItem;
            var before = V2pnRoutePlan.Snapshot(ui, Preset ?? "", "");
            if (!V2pnBackups.Capture())
            {
                Message(T("Не удалось сохранить копию. Правила остались прежними.",
                    "Backup failed. Rules were left unchanged."));
                return;
            }
            var samePreset = Preset == profile.Preset;
            try
            {
                V2pnRoutePlan.Restore(ui, profile);
                if (await ConfigTextHandler.SaveConfig() != 0) throw new IOException();
                if (samePreset)
                {
                    await PersistRulesAsync(before, ui.V2pnTemporaryRoutes);
                }
                else if (!await _host.SelectPresetAsync(kind, confirmed: true))
                {
                    throw new InvalidOperationException("Failed to apply preset.");
                }
                _host.togBlockAds.IsChecked = ui.V2pnBlockAds;
            }
            catch
            {
                V2pnRoutePlan.Restore(ui, before);
                await ConfigTextHandler.SaveConfig();
                await RoutingPresets.EnsureAsync(_config);
                if (Preset != before.Preset && before.Preset.Length > 0) await _host.ActivateRoutingAsync(before.Preset, true);
                throw;
            }
            Select(3);
            Message(T("Применён профиль «", "Applied “") + profile.Name + T("».", "”."));
        }
    }
}
