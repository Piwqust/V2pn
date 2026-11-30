namespace v2rayN.Desktop.Common;

internal static class ExternalLink
{
    public static void Open(string? url)
    {
        if (Normalize(url) is { } target)
        {
            ProcUtils.ProcessStart(target);
        }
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
