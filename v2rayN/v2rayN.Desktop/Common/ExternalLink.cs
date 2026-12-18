namespace v2rayN.Desktop.Common;

internal static class ExternalLink
{
    public static void Open(string? url)
    {
        if (Normalize(url) is { } target)
        {
            Start(target);
        }
    }

    /// <summary>A letter to an address that came with a provider's pack; false when it is not one.</summary>
    public static bool Mail(string address)
    {
        if (!System.Net.Mail.MailAddress.TryCreate(address, out var mail) || mail.Address != address || address.AsSpan().IndexOfAny("?&% \"") >= 0)
        {
            return false;
        }
        Start("mailto:" + address);
        return true;
    }

    private static void Start(string target)
    {
        // A test run in the background must not open the browser in front of the owner.
        if (OffscreenMode.IsOn)
        {
            Logging.SaveLog($"V2pn background mode: would open {target}");
            return;
        }
        ProcUtils.ProcessStart(target);
    }

    internal static string? Normalize(string? url)
    {
        var text = url?.Trim();
        if (text == null
            || text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\')
            || !Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            return null;
        }

        // Subscription banners and support links also use Telegram's registered protocol.
        if (uri.Scheme == "tg")
        {
            return text.Length > 3 && uri.UserInfo.Length == 0 ? SubPanelHeaders.ParseSecureLink(text) : null;
        }

        var web = (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && text.StartsWith(uri.Scheme + "://", StringComparison.OrdinalIgnoreCase)
            && uri.Host.Length > 0 && uri.UserInfo.Length == 0;
        return web ? uri.AbsoluteUri : null;
    }
}
