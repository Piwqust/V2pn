namespace ServiceLib.Handler.SysProxy;

public static class SysProxyHandler
{
    private static readonly string _tag = "SysProxyHandler";
    private static readonly Lazy<PacManager> _pacManager = new(() => new PacManager());

    public static async Task<bool> UpdateSysProxy(Config config, bool forceDisable)
    {
        // V2pn: screenshots and UI checks run a sandbox in the everyday mode (system proxy) next to the
        // V2pn in use. With this set the sandbox shows that mode but never touches the real proxy. Every build
        // that is not a release honours it: a sandbox on a Mac is a Release build of the working tree
        // (tools/mac-sandbox.sh sets it in the bundle), and one that took over v2rayN's settings, port included,
        // switched off the system proxy of the V2pn in use when it quit.
        if (!V2pnInfo.IsRelease && Environment.GetEnvironmentVariable("V2PN_KEEP_SYSTEM_PROXY") == "1")
        {
            return true;
        }
        var type = config.SystemProxyItem.SysProxyType;

        if (forceDisable && type != ESysProxyType.Unchanged)
        {
            type = ESysProxyType.ForcedClear;
        }

        try
        {
            var port = AppManager.Instance.GetLocalPort(EInboundProtocol.socks);
            if (port <= 0)
            {
                return false;
            }
            // V2pn: whether a proxy that is set is V2pn's reads the registry and connects to the local port (up to 0.2 s);
            // this method is called from the window's thread, so that is not done inside the switch below.
            var windowsProxyIsOurs = type == ESysProxyType.ForcedClear && Utils.IsWindows()
                && await Task.Run(() => OperatingSystem.IsWindows() && V2pnConnection.WindowsProxyIsOurs(port, AppManager.Instance.GetLocalPort(EInboundProtocol.pac)));
            switch (type)
            {
                case ESysProxyType.ForcedChange when Utils.IsWindows():
                    var (strProxy, strExceptions) = GetWindowsProxyString(config, port);
                    ProxySettingWindows.SetProxy(strProxy, strExceptions, 2);
                    break;

                case ESysProxyType.ForcedChange when Utils.IsLinux():
                    var exceptions = SanitizeExceptions(config);
                    await ProxySettingLinux.SetProxy(Global.Loopback, port, exceptions);
                    break;

                case ESysProxyType.ForcedChange when Utils.IsMacOS():
                    var exceptions2 = SanitizeExceptions(config);
                    await ProxySettingOSX.SetProxy(Global.Loopback, port, exceptions2);
                    break;

                // V2pn: only clear a proxy V2pn set; another VPN client's stays.
                case ESysProxyType.ForcedClear when Utils.IsWindows() && windowsProxyIsOurs:
                    ProxySettingWindows.UnsetProxy();
                    break;

                case ESysProxyType.ForcedClear when Utils.IsWindows():
                    break;

                case ESysProxyType.ForcedClear when Utils.IsLinux():
                    await ProxySettingLinux.UnsetProxy();
                    break;

                // V2pn: the same rule on a Mac. Another client's proxy (v2rayN on its own port) stays.
                case ESysProxyType.ForcedClear when Utils.IsMacOS():
                    if (await V2pnConnection.MacProxyIsOursAsync(port))
                    {
                        await ProxySettingOSX.UnsetProxy();
                    }
                    break;

                case ESysProxyType.Pac when Utils.IsWindows():
                    await SetWindowsProxyPac(port);
                    break;
            }

            if (type != ESysProxyType.Pac && Utils.IsWindows())
            {
                _pacManager.Value.Stop();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        return true;
    }

    /// <summary>
    /// V2pn: V2pn has set the system proxy and Windows uses another one now, or none: a program changed it since. PAC and
    /// "don't change system settings" are never "taken": V2pn has no single value to compare there.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal static bool WindowsProxyTaken(Config config)
    {
        if (config.TunModeItem.EnableTun || config.SystemProxyItem.SysProxyType != ESysProxyType.ForcedChange
            || (!V2pnInfo.IsRelease && Environment.GetEnvironmentVariable("V2PN_KEEP_SYSTEM_PROXY") == "1"))
        {
            return false;
        }
        try
        {
            var (expected, _) = GetWindowsProxyString(config, AppManager.Instance.GetLocalPort(EInboundProtocol.socks));
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", false);
            return key != null && ProxyTaken(key.GetValue("ProxyEnable") is int on && on != 0, key.GetValue("ProxyServer") as string, expected);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return false;
        }
    }

    internal static bool ProxyTaken(bool enabled, string? server, string expected) =>
        !enabled || !string.Equals(server?.Trim(), expected.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string SanitizeExceptions(Config config)
    {
        var exceptions = config.SystemProxyItem.SystemProxyExceptions;
        if (exceptions.IsNullOrEmpty())
        {
            return string.Empty;
        }

        var items = exceptions
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(item => item.Replace(" ", string.Empty))
            .Where(item => item.Length > 0);

        return string.Join(',', items);
    }

    private static (string strProxy, string strExceptions) GetWindowsProxyString(Config config, int port)
    {
        var strExceptions = config.SystemProxyItem.SystemProxyExceptions.Replace(" ", "");
        if (config.SystemProxyItem.NotProxyLocalAddress)
        {
            strExceptions = $"<local>;{strExceptions}";
        }

        var strProxy = string.Empty;
        if (config.SystemProxyItem.SystemProxyAdvancedProtocol.IsNullOrEmpty())
        {
            strProxy = $"{Global.Loopback}:{port}";
        }
        else
        {
            strProxy = config.SystemProxyItem.SystemProxyAdvancedProtocol
                .Replace("{ip}", Global.Loopback)
                .Replace("{http_port}", port.ToString())
                .Replace("{socks_port}", port.ToString());
        }

        return (strProxy, strExceptions);
    }

    [SupportedOSPlatform("windows")]
    private static async Task SetWindowsProxyPac(int port)
    {
        var portPac = AppManager.Instance.GetLocalPort(EInboundProtocol.pac);
        await _pacManager.Value.StartAsync(port, portPac);
        var strProxy = $"{Global.HttpProtocol}{Global.Loopback}:{portPac}/pac?t={DateTime.Now.Ticks}";
        ProxySettingWindows.SetProxy(strProxy, "", 4);
    }
}
