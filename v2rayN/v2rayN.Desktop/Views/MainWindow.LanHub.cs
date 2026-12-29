using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class MainWindow
{
    private sealed partial class RoutesHub
    {
        private Bitmap? _qr;
        private void ClearQr()
        {
            _qr?.Dispose();
            _qr = null;
        }

        private async Task LoadLanAsync(int revision)
        {
            try
            {
                var inbound = _config.Inbound.First();
                var port = V2pnLan.Port(inbound);
                var trusted = _config.UiItem.V2pnTrustedLan;
                var secured = inbound.NewPort4LAN && inbound.User.IsNotEmpty() && inbound.Pass.IsNotEmpty();
                _page.Children.Add(Title(inbound.AllowLANConn
                    ? T($"Локальный прокси · порт {port}", $"Local proxy · port {port}")
                    : T("Доступ из сети выключен", "Network sharing is off")));
                if (inbound.AllowLANConn)
                {
                    _page.Children.Add(Hint(secured
                        ? T("Для входа нужен пароль. QR-код и адрес не содержат учётных данных.",
                            "Password required. Neither the address nor the QR code contains credentials.")
                        : T("Пароль не задан. Устройства, которым разрешён доступ к порту, могут использовать прокси.",
                            "No password. Devices allowed to reach this port can use the proxy.")));
                }
                var actions = Row(ActionButton(T("Порт и пароль", "Port and password"), () =>
                {
                    OpenSettings = true;
                    DesktopDialog.Close(this);
                    return Task.CompletedTask;
                }), ActionButton(T("Обновить", "Refresh"), () =>
                {
                    Select(4);
                    return Task.CompletedTask;
                }));
                _page.Children.Add(actions);
                if (trusted != null)
                {
                    _page.Children.Add(Hint(T("Доверенная сеть · ", "Trusted network · ") +
                        (_host._lanRelay.Address ?? T("TCP-доступ закрыт или ещё не подтверждён", "TCP access closed or pending"))));
                    _page.Children.Add(ActionButton(T("Снять ограничение по сети", "Remove network restriction"),
                        () => SetTrustedAsync(null)));
                }
                if (!inbound.AllowLANConn) return;
                _page.Children.Add(Hint(T("Настройте HTTP или SOCKS5 на телефоне. В QR-коде указан адрес SOCKS5. Клиент должен поддерживать этот формат.",
                    "Configure HTTP or SOCKS5 on your phone. The QR code is a SOCKS5 address for compatible apps.")));
                if (OffscreenMode.IsOn || Environment.GetEnvironmentVariable("V2PN_KEEP_SYSTEM_PROXY") == "1")
                {
                    _page.Children.Add(Hint(T("В тестовом режиме сетевые адреса скрыты.", "Addresses are hidden in test mode.")));
                    return;
                }
                var active = CoreManager.Instance.IsConnectionAlive && !V2pnConnection.IsOff(_config);
                if (!active)
                    _page.Children.Add(Hint(T("Подключение не активно. Ниже показаны адреса адаптеров.", "Disconnected. Adapter addresses are shown below.")));
                var loading = Hint(T("Читаем адреса адаптеров…", "Reading adapter addresses…"));
                _page.Children.Add(loading);
                var adapters = await Task.Run(() => V2pnLan.Adapters(OperatingSystem.IsWindows()));
                if (revision != _revision) return;
                _page.Children.Remove(loading);
                if (adapters.Count == 0) _page.Children.Add(Hint(T("Частный адрес IPv4 не найден.", "No private IPv4 address found.")));
                if (OperatingSystem.IsWindows())
                    _page.Children.Add(Hint(T("Ограничение работает для TCP на одном адаптере Windows с известным маршрутизатором. При смене сети доступ закрывается. Конфигурации с внешними входящими портами несовместимы с ограничением.",
                        "Restricted sharing uses TCP on one Windows adapter with an identifiable router. A network change closes access. Configurations with externally exposed inbounds are incompatible.")));
                var image = new Image { Width = 172, Height = 172, IsVisible = false };
                foreach (var adapter in adapters)
                {
                    var endpoint = $"{adapter.Address}:{port}";
                    _page.Children.Add(new Border { Classes = { "hairline" } });
                    _page.Children.Add(Title($"{adapter.Name} · {endpoint}"));
                    var row = Row();
                    if (trusted == null || adapter.Address.ToString() == _host._lanRelay.Address)
                    {
                        row.Children.Add(ActionButton(T("Скопировать", "Copy address"), async () =>
                        {
                            await AvaUtils.SetClipboardData(this, endpoint);
                            Message(T("Скопирован адрес ", "Copied ") + endpoint);
                        }));
                        row.Children.Add(ActionButton(T("QR-код", "QR code"), () =>
                        {
                            image.Source = null;
                            ClearQr();
                            var bytes = QRCodeUtils.GenQRCode("socks5://" + endpoint);
                            if (bytes != null)
                            {
                                using var stream = new MemoryStream(bytes);
                                image.Source = _qr = new Bitmap(stream);
                                image.IsVisible = true;
                                Message(T("QR-код для ", "QR code for ") + endpoint);
                                image.BringIntoView();
                            }
                            return Task.CompletedTask;
                        }));
                    }
                    if (adapter.Key != null && trusted != adapter.Key)
                        row.Children.Add(ActionButton(T("Только в этой сети", "Only on this network"), () => SetTrustedAsync(adapter.Key)));
                    _page.Children.Add(row);
                }
                _page.Children.Add(image);
                _page.Children.Add(new Border { Classes = { "hairline" } });
                _page.Children.Add(Title(T("Активные клиенты TCP", "Active TCP clients")));
                var clients = !active ? [] : trusted != null ? _host._lanRelay.Clients() :
                    await Task.Run(() => V2pnLan.Clients(port));
                if (revision != _revision) return;
                if (clients.Count == 0) _page.Children.Add(Hint(T("Нет активных клиентов.", "No active clients.")));
                foreach (var client in clients)
                {
                    var text = $"{client.Address} · " + T($"Соединения {client.Connections}", $"Connections {client.Connections}");
                    if (client.Sent is { } sent && client.Received is { } received)
                        text += $" · ↑ {sent / 1024:N0} KiB · ↓ {received / 1024:N0} KiB";
                    _page.Children.Add(Hint(text));
                }
                _page.Children.Add(Hint(trusted == null
                    ? T("Список по порту на момент обновления. Счётчики по устройствам доступны в режиме доверенной сети.",
                        "Snapshot by port. Per-device counters are available with restricted sharing.")
                    : T("Счётчики с начала работы этого TCP-порта. Нажмите «Обновить» для свежих данных.",
                        "Counters since this TCP listener started. Refresh for current values.")));
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(LoadLanAsync), ex);
                if (revision == _revision) Message(T("Не удалось прочитать состояние сети.", "Could not read network status."));
            }
        }

        private async Task SetTrustedAsync(string? key)
        {
            bool Running() => !V2pnConnection.IsOff(_config) || CoreManager.Instance.IsCoreAlive ||
                V2pnPortOwner.Find(V2pnLan.Port(_config.Inbound.First())) != null;
            if (Running())
            {
                Message(T("Сначала отключите соединение в удобный момент. Пока порт занят, режим доступа изменить нельзя.",
                    "Disconnect when convenient. Access mode cannot change while the port is in use."));
                return;
            }
            var warning = key == null
                ? T("При включённом доступе из сети прокси станет доступен на всех адаптерах. Доступ определяет брандмауэр.",
                    "When sharing is on, the proxy will listen on all adapters permitted by the firewall.")
                : T("Прокси будет доступен только в выбранной частной сети по TCP. UDP с других устройств отключится. Если маршрутизатор не удастся опознать, сетевой доступ закроется.",
                    "The proxy will accept TCP only on this private network. UDP sharing stops. If the router cannot be identified, network access closes.");
            if (V2pnWorkGuard.Active) warning += T(" Включён режим непрерывной работы.", " Work protection is active.");
            if (await UI.ShowYesNo(warning, T("Применить", "Apply"), danger: key == null) != ButtonResult.Yes) return;
            if (Running() || !V2pnBackups.Capture()) throw new IOException("LAN mode unchanged.");
            var old = _config.UiItem.V2pnTrustedLan;
            _config.UiItem.V2pnTrustedLan = key;
            if (await ConfigTextHandler.SaveConfig() != 0)
            {
                _config.UiItem.V2pnTrustedLan = old;
                throw new IOException("Save failed.");
            }
            _host._lanRelay.Close();
            Select(4);
            Message(T("Сохранено. Обновите список после подключения и проверьте состояние порта.",
                "Saved. Refresh after connecting to check the listener status."));
        }
    }
}
