namespace ServiceLib;

/// <summary>What a core that would not start said was wrong, as far as V2pn recognises it.</summary>
public enum EV2pnCoreErrorKind
{
    /// <summary>The core gave a reason V2pn has no words for: its own line is shown.</summary>
    Other,

    /// <summary>The server's REALITY key or short id is not one the core accepts.</summary>
    ServerKey,

    /// <summary>The core cannot read the server's other settings: its transport, protocol or a value in them.</summary>
    ServerSettings,

    /// <summary>The routing names a list of sites or addresses the core's files do not have.</summary>
    RuleList,

    /// <summary>A port the core needs belongs to another program.</summary>
    PortInUse,

    /// <summary>The system refused the core something: the tunnel without rights, a file, an adapter.</summary>
    NoPermission,
}

/// <param name="Line">The core's own last word, with addresses, keys, ids and folders cut out (<see cref="V2pnCoreError.Redact"/>).</param>
public sealed record V2pnCoreError(EV2pnCoreErrorKind Kind, string Line)
{
    private const int MaxLine = 200;

    /// <summary>Whether another server, or the same one with new settings, is the way out.</summary>
    public bool IsAboutTheServer => Kind is EV2pnCoreErrorKind.ServerKey or EV2pnCoreErrorKind.ServerSettings;

    /// <summary>The kind as the control channel names it; null when V2pn has no words for it.</summary>
    public string? Code => Kind switch
    {
        EV2pnCoreErrorKind.ServerKey => "server-key",
        EV2pnCoreErrorKind.ServerSettings => "server-settings",
        EV2pnCoreErrorKind.RuleList => "rule-list",
        EV2pnCoreErrorKind.PortInUse => "port-in-use",
        EV2pnCoreErrorKind.NoPermission => "no-permission",
        _ => null,
    };

    /// <summary>The words of the control channel for <paramref name="code"/>. Fixed texts only: nothing the core wrote goes out there.</summary>
    public static string? Describe(string? code, V2pnControlText t) => code switch
    {
        "server-key" => t.T("the server's REALITY key is not valid", "у сервера неправильный ключ REALITY"),
        "server-settings" => t.T("the core cannot read the server's settings", "ядро не понимает настройки сервера"),
        "rule-list" => t.T("a list the routing needs is missing from the core's files", "в файлах ядра нет списка, нужного маршруту"),
        "port-in-use" => t.T("a port the core needs is taken", "нужный ядру порт занят"),
        "no-permission" => t.T("the system refused the core access", "система не дала ядру доступ"),
        _ => null,
    };

    /// <summary>
    /// The reason in a core's output: Xray's "Failed to start:" chain (its last link), sing-box's FATAL line,
    /// mihomo's fatal or error message. Null when the output holds none of these, so nothing is guessed.
    /// </summary>
    public static V2pnCoreError? Read(IEnumerable<string> output)
    {
        var lines = output.Select(l => Ansi.Replace(l, string.Empty).Trim()).Where(l => l.Length > 0).ToList();
        var (whole, last) = Xray(lines) ?? SingBox(lines) ?? Mihomo(lines) ?? default;
        if (whole == null || last == null)
        {
            return null;
        }
        var shown = Redact(last);
        return new V2pnCoreError(KindOf(whole), shown.Length <= MaxLine ? shown : shown[..(MaxLine - 1)] + "…");
    }

    private static readonly Regex Ansi = new(@"\x1B\[[0-9;]*[A-Za-z]", RegexOptions.CultureInvariant);

    private static (string Whole, string Last)? Xray(List<string> lines)
    {
        const string marker = "Failed to start:";
        var line = lines.LastOrDefault(l => l.Contains(marker, StringComparison.Ordinal));
        if (line == null)
        {
            return null;
        }
        var chain = line[(line.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..];
        // "infra/conf: invalid …": the package that spoke is of no use to a person.
        var links = chain.Split(" > ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(link => Regex.Replace(link, @"^(?:[a-z0-9_]+/)+[a-z0-9_]+:\s*", string.Empty)).ToArray();
        if (links.Length == 0)
        {
            return null;
        }
        // "failed to check code RU-BLOCKED from geosite.dat > EOF": the last link alone says nothing.
        return (chain, links.Length > 1 && links[^1] is "EOF" or "unexpected EOF" ? $"{links[^2]}: {links[^1]}" : links[^1]);
    }

    private static (string Whole, string Last)? SingBox(List<string> lines)
    {
        var match = lines.Select(l => Regex.Match(l, @"\bFATAL(?:\[\d+\])?\s+(.+)$")).LastOrDefault(m => m.Success);
        return match == null ? null : (match.Groups[1].Value, match.Groups[1].Value);
    }

    private static (string Whole, string Last)? Mihomo(List<string> lines)
    {
        var matches = lines.Select(l => Regex.Match(l, "level=(fatal|error)\\s+msg=\"(.+)\"\\s*$")).Where(m => m.Success).ToList();
        var match = matches.LastOrDefault(m => m.Groups[1].Value == "fatal") ?? matches.LastOrDefault();
        return match == null ? null : (match.Groups[2].Value, match.Groups[2].Value);
    }

    private static EV2pnCoreErrorKind KindOf(string text)
    {
        bool Has(params string[] words) => words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
        if (Has("geosite", "geoip", "rule-set", "rule_set") && Has("not found", "failed to load", "no such file", "cannot find", "missing", "failed to check code"))
        {
            return EV2pnCoreErrorKind.RuleList;
        }
        if (Has("address already in use", "only one usage of each socket address"))
        {
            return EV2pnCoreErrorKind.PortInUse;
        }
        if (Has("access is denied", "operation not permitted", "permission denied"))
        {
            return EV2pnCoreErrorKind.NoPermission;
        }
        // Xray calls the REALITY public key "password" in new versions and "publicKey" in older ones.
        if (Has("reality", "short_id", "shortid") && Has("\"password\"", "publickey", "public_key", "public key", "shortid", "short_id", "short id"))
        {
            return EV2pnCoreErrorKind.ServerKey;
        }
        if (Has("outbound", "stream settings", "unknown transport", "unknown config id", "unknown protocol", "proxy 0:", "proxies["))
        {
            return EV2pnCoreErrorKind.ServerSettings;
        }
        return EV2pnCoreErrorKind.Other;
    }

    // A value named by its field: invalid "password": X, uuid=X, short_id: X.
    private static readonly Regex NamedValue = new(
        """(?<name>["']?\b(?:password|passwd|publickey|public_key|public key|privatekey|private_key|shortid|short_id|short id|uuid|user|username|token|secret|auth|pbk|sid|id|key)\b["']?\s*[:=]\s*)(?:"[^"]*"|'[^']*'|[^\s,;}\]]+)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex Link = new(@"\b[a-z][a-z0-9+.\-]*://[^\s""'\]]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex Uuid = new(@"\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // A path on a Windows or Unix disk, which names the person's folder; spaces inside it belong to it.
    private static readonly Regex Folder = new(@"(?:[A-Za-z]:[\\/]|/(?:Users|home|var|private|tmp|opt|Library|Applications)/)[^:""'\[\]<>|]*",
        RegexOptions.CultureInvariant);

    private static readonly Regex Ip4 = new(@"\b\d{1,3}(?:\.\d{1,3}){3}(?::\d+)?\b", RegexOptions.CultureInvariant);

    private static readonly Regex Ip6 = new(@"\[?(?<![\w:])(?:[0-9a-f]{0,4}:){3,7}[0-9a-f]{0,4}(?![\w:])\]?(?::\d+)?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Host names. The files cores name (geosite.dat, config.json) are not hosts, and neither is a dotted path inside
    // a config ("outbounds[0].tls.reality.public_key"), which starts after a dot or goes on into another word.
    private static readonly Regex Host = new(
        @"(?<![\w.\]\-])(?:[a-z0-9](?:[a-z0-9\-]*[a-z0-9])?\.)+(?!(?:dat|json|yaml|yml|exe|db|log|srs|mmdb|go|conf)\b)[a-z]{2,24}(?![\w\-]|\.\w)(?::\d+)?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Whatever else looks like a key: a long run of base64 characters with letters and digits in it.
    private static readonly Regex Key = new(@"(?<![A-Za-z0-9+_=\-])(?=[A-Za-z0-9+_=\-]*\d)(?=[A-Za-z0-9+_=\-]*[A-Za-z])[A-Za-z0-9+_=\-]{20,}",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// <paramref name="line"/> fit to be shown and written to the log: addresses, links, ids, keys and folders are
    /// replaced by "…". A file keeps its name, which often is the whole point ("geosite.dat: not found").
    /// </summary>
    public static string Redact(string line)
    {
        var text = Ansi.Replace(line, string.Empty);
        text = Link.Replace(text, "…");
        text = Folder.Replace(text, m => FileName(m.Value));
        text = NamedValue.Replace(text, "${name}…");
        text = Uuid.Replace(text, "…");
        text = Ip4.Replace(text, "…");
        text = Ip6.Replace(text, "…");
        text = Host.Replace(text, "…");
        text = Key.Replace(text, "…");
        return text.Trim();
    }

    private static string FileName(string path)
    {
        var name = path.TrimEnd().Split('\\', '/').LastOrDefault() ?? string.Empty;
        var kept = Regex.IsMatch(name, @"^[\w.\-]+\.(?:dat|json|yaml|yml|exe|db|log|srs|mmdb)$") ? name : "…";
        // The space before whatever followed the path stays.
        return path.EndsWith(' ') ? kept + " " : kept;
    }
}
