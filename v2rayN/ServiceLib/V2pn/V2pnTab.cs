namespace ServiceLib;

/// <summary>The kinds of blocks a provider's tab is built from. V2pn draws every one of them; a tab only names them.</summary>
public static class V2pnTabKinds
{
    public const string Connect = "connect";
    public const string Servers = "servers";
    public const string Map = "map";
    public const string Route = "route";
    public const string Speed = "speed";
    public const string Stat = "stat";
    public const string Usage = "usage";
    public const string Plan = "plan";
    public const string Tariffs = "tariffs";
    public const string Devices = "devices";
    public const string Modes = "modes";
    public const string News = "news";
    public const string Diag = "diag";
    public const string Help = "help";
    public const string Faq = "faq";
    public const string Options = "options";
    public const string Text = "text";
    public const string Button = "button";
    public const string Picture = "picture";
    public const string Ascii = "ascii";
    public const string Qr = "qr";

    /// <summary>Each kind with its looks, the usual one first; a kind without looks has none to choose.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Looks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        [Connect] = ["panel", "switch", "round", "line", "lever"],
        [Servers] = ["table", "cards", "list", "race"],
        [Map] = ["map", "globe"],
        [Route] = [],
        [Speed] = ["speed", "ping", "speed-ascii", "ping-ascii", "board-ascii"],
        [Stat] = ["left", "days", "ping", "down", "time"],
        [Usage] = [],
        [Plan] = [],
        [Tariffs] = [],
        [Devices] = [],
        [Modes] = [],
        [News] = [],
        [Diag] = ["list", "chain"],
        [Help] = [],
        [Faq] = [],
        [Options] = [],
        [Text] = [],
        [Button] = [],
        [Picture] = [],
        [Ascii] = ["state", "always", "wires", "fly"],
        [Qr] = [],
    };

    private static readonly IReadOnlyList<string> SecondLooks = ["lever", "race", "globe", "chain", "speed-ascii", "ping-ascii", "board-ascii"];

    /// <summary>What came with the second format: a tab that has any of it says "v": 2, so that an older V2pn leaves it out instead of refusing the tab.</summary>
    /// <param name="look">As the tab names it: a map and a check had no looks in the first format, so any look of theirs is of the second.</param>
    public static bool IsSecond(string kind, string? look) => kind is Ascii or Qr || (look != null && (kind is Map or Diag || SecondLooks.Contains(look)));
}

/// <summary>What a tile stands on: the card, the ink, the accent, the second colour, or nothing.</summary>
public static class V2pnTabTones
{
    public const string Card = "card";
    public const string Ink = "ink";
    public const string Accent = "accent";
    public const string Extra = "extra";
    public const string None = "none";

    public static readonly IReadOnlyList<string> All = [Card, Ink, Accent, Extra, None];
}

/// <summary>What a provider's own button may ask V2pn for. There is no other way for a tab to do anything.</summary>
public static class V2pnTabTaps
{
    public const string Toggle = "toggle";
    public const string Best = "best";
    public const string Cabinet = "cabinet";
    public const string Pay = "pay";
    public const string Support = "support";

    public static readonly IReadOnlyList<string> All = [Toggle, Best, Cabinet, Pay, Support];
}

/// <summary>One tile: its kind, its look and tone, its size on a grid of 12 columns, and the provider's words for it.</summary>
/// <param name="Items">Rows of words ("a | b | c"), already split; what each column means belongs to the kind.</param>
/// <param name="Src">A picture of the pack.</param>
/// <param name="Art">A drawing made of characters, line by line.</param>
/// <param name="Lit">Which of its characters are lamps: a "1" in the same place. They light up in the tab's accent.</param>
public sealed record V2pnTabBlock(string Id, string Kind, string? Look, string Tone, int W, int H)
{
    public string? Title { get; init; }

    public IReadOnlyList<IReadOnlyList<string>> Items { get; init; } = [];

    public string? Body { get; init; }

    public string? Button { get; init; }

    public string? Note { get; init; }

    public string Tap { get; init; } = V2pnTabTaps.Cabinet;

    public string? Src { get; init; }

    public IReadOnlyList<string> Art { get; init; } = [];

    public IReadOnlyList<string> Lit { get; init; } = [];
}

public sealed record V2pnTabPage(string Id, string Name, string Icon, IReadOnlyList<V2pnTabBlock> Blocks);

/// <summary>The five colours of a tab, "#RRGGBB".</summary>
public sealed record V2pnTabColors(string Bg, string Card, string Ink, string Accent, string Extra);

/// <summary>The tab's colours, type and shape.</summary>
public sealed record V2pnTabLook(V2pnTabColors Colors, string Text, string Head, int Radius, int Gap, bool Lines)
{
    /// <summary>The colours while the VPN is off: the light goes on with the connection. Null where one set serves both.</summary>
    public V2pnTabColors? Off { get; init; }

    /// <summary>The words for the connection and the address change as if a cipher were being broken.</summary>
    public bool Cipher { get; init; }
}

/// <summary>The provider's words for the connection, e.g. "Подключено" and "Отключиться".</summary>
public sealed record V2pnTabWords(string Off, string Wait, string On, string Go, string Cancel, string Stop);

/// <summary>Where the tab's buttons lead. Every one is on the provider's own site or in Telegram (V2pnPartnerLinks).</summary>
/// <param name="Reserve">Where to pay when the payment page does not open without the VPN: a mirror or a bot.</param>
public sealed record V2pnTabLinks(string? Pay, string? Reserve, string? Support, string? Mail, string? Cabinet)
{
    public static readonly V2pnTabLinks None = new(null, null, null, null, null);
}

/// <summary>
/// partner.json "tab": the whole inside of a provider's tab, as data. Up to six screens of blocks V2pn draws itself, with
/// the provider's colours, words and links. There is no field that takes code, markup or an address to load anything from.
/// </summary>
/// <param name="Nav">left, top or bottom.</param>
public sealed record V2pnTab(string Nav, V2pnTabLook Look, V2pnTabWords Words, V2pnTabLinks Links, IReadOnlyList<V2pnTabPage> Pages)
{
    /// <summary>The tab was made for a newer V2pn and something of it is left out here: the person is told an update brings it.</summary>
    public bool NeedsNewer { get; init; }

    /// <summary>The provider's own number for it ("1.2"), shown in the tab's menu; null when it gives none.</summary>
    public string? Version { get; init; }

    /// <summary>Changes whenever anything that is drawn changes.</summary>
    public string Key { get; init; } = string.Empty;

    public bool Has(string kind) => Pages.Any(p => p.Blocks.Any(b => b.Kind == kind));
}

/// <summary>
/// Reads "tab" strictly. In a tab of this V2pn's own format (<see cref="Format"/>) anything that is not on the lists
/// refuses the whole tab, with the place of the mistake, so the editor and the hub can show it; V2pn then keeps its own layout for
/// the provider. A tab of a newer format keeps working: what this V2pn does not know is left out and
/// <see cref="V2pnTab.NeedsNewer"/> says so. Links off the provider's site and colours that are not colours refuse either.
/// </summary>
public static class V2pnTabReader
{
    public const int Format = 2;
    public const int MaxPages = 6;
    public const int MaxBlocks = 16;
    public const int Columns = 12;
    public const int MaxRows = 8;
    public const int MaxArtColumns = 160;
    public const int MaxArtRows = 100;
    private const int MaxItems = 24;

    public static readonly IReadOnlyList<string> Navs = ["left", "top", "bottom"];

    /// <summary>The families V2pn carries, so a tab adds nothing to its size by naming one.</summary>
    public static readonly IReadOnlyList<string> Fonts = ["Geist", "Inter", "Spectral", "Geist Mono"];

    public static readonly IReadOnlyList<string> Icons =
    [
        "home", "globe", "chart", "card", "help", "users", "game", "film", "phone", "all", "power", "star", "pc", "mob", "tv",
        "chat", "mail", "bell", "gear", "route", "text", "image", "hash", "pulse", "list",
    ];

    private static readonly Regex Id = new("^[a-z0-9-]{1,20}$", RegexOptions.CultureInvariant);
    private static readonly Regex VersionText = new("^[0-9A-Za-z][0-9A-Za-z.-]{0,11}$", RegexOptions.CultureInvariant);
    private static readonly Regex Mail = new(@"^[\w.+-]{1,40}@([A-Za-z0-9-]+\.)+[A-Za-z]{2,24}$", RegexOptions.CultureInvariant | RegexOptions.ECMAScript);

    private sealed class Mistake(string message) : Exception(message);

    /// <param name="domains">The domains of the provider's listing: its links stay on them, their site or Telegram.</param>
    /// <param name="isPicture">Tells a picture of the pack.</param>
    /// <param name="problem">Why there is no tab; empty when there is one or the pack has none.</param>
    public static V2pnTab? Parse(JsonNode? node, IReadOnlyList<string> domains, Func<string, bool> isPicture, out string problem)
    {
        problem = string.Empty;
        if (node == null)
        {
            return null;
        }
        try
        {
            return new Reader(domains, isPicture).Tab(node);
        }
        catch (Mistake ex)
        {
            problem = ex.Message;
            return null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            problem = "tab has something .NET cannot read";
            return null;
        }
    }

    /// <summary>"a | b | c" lines as rows of trimmed cells; empty lines are left out.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Rows(string? text) =>
        (text ?? string.Empty).Split('\n').Select(l => (IReadOnlyList<string>)l.Split('|').Select(c => c.Trim()).ToList())
            .Where(r => r[0].Length > 0).Take(MaxItems).ToList();

    private sealed class Reader(IReadOnlyList<string> domains, Func<string, bool> isPicture)
    {
        private int _format = 1;
        private bool _newer;
        private bool _leftOut;

        public V2pnTab Tab(JsonNode node)
        {
            var root = Object(node, "tab");
            _format = root["v"] is { } v ? Int(v, 1, int.MaxValue, "tab.v") : 1;
            _newer = _format > Format;
            Keys(root, ["v", "version", "nav", "look", "words", "links", "pages"], "tab");
            var version = Text(root["version"]);
            if (root["version"] != null && (version == null || !VersionText.IsMatch(version)))
            {
                throw new Mistake("tab.version is not up to 12 letters, digits, dots and dashes");
            }

            var look = Object(root["look"], "tab.look");
            Keys(look, ["colors", "off", "text", "head", "radius", "gap", "lines", "cipher"], "tab.look");
            foreach (var field in new[] { "off", "cipher" }.Where(f => _format < 2 && look[f] != null))
            {
                throw new Mistake($"tab.look.{field} is of the second format: tab.v has to be 2");
            }

            var words = Object(root["words"], "tab.words");
            Keys(words, ["off", "wait", "on", "go", "cancel", "stop"], "tab.words");
            string Word(string name) => Words(words[name], 24, $"tab.words.{name}") is { Length: > 0 } word ? word : throw new Mistake($"tab.words.{name} is empty");

            var tab = new V2pnTab(
                OneOf(root["nav"], Navs, "tab.nav", "left"),
                new V2pnTabLook(Colors(look["colors"], "tab.look.colors"),
                    OneOf(look["text"], Fonts, "tab.look.text", Fonts[0]), OneOf(look["head"], Fonts, "tab.look.head", Fonts[0]),
                    Int(look["radius"], 0, 40, "tab.look.radius"), Int(look["gap"], 0, 24, "tab.look.gap"), Flag(look["lines"], "tab.look.lines"))
                {
                    Off = look["off"] == null ? null : Colors(look["off"], "tab.look.off"),
                    Cipher = Flag(look["cipher"], "tab.look.cipher"),
                },
                new V2pnTabWords(Word("off"), Word("wait"), Word("on"), Word("go"), Word("cancel"), Word("stop")),
                Links(root["links"]),
                Pages(root["pages"]));
            return tab with
            {
                NeedsNewer = _leftOut,
                Version = version,
                Key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(node.ToJsonString())))[..16],
            };
        }

        private V2pnTabColors Colors(JsonNode? node, string at)
        {
            var colors = Object(node, at);
            Keys(colors, ["bg", "card", "ink", "accent", "extra"], at);
            string Colour(string name) => V2pnColor.TryParse(Text(colors[name]))?.Hex ?? throw new Mistake($"{at}.{name} is not a #RRGGBB colour");
            return new V2pnTabColors(Colour("bg"), Colour("card"), Colour("ink"), Colour("accent"), Colour("extra"));
        }

        private V2pnTabLinks Links(JsonNode? node)
        {
            if (node == null)
            {
                return V2pnTabLinks.None;
            }
            var links = Object(node, "tab.links");
            Keys(links, ["pay", "reserve", "support", "mail", "cabinet"], "tab.links");
            string? Link(string name)
            {
                if (links[name] == null)
                {
                    return null;
                }
                var url = Text(links[name]);
                return url is { Length: <= 200 } && V2pnPartnerLinks.Allowed(url, domains)
                    ? url.Trim()
                    : throw new Mistake($"tab.links.{name} is not an https address on {domains.FirstOrDefault()} or in Telegram");
            }
            string? mail = null;
            if (links["mail"] != null)
            {
                mail = Text(links["mail"]);
                if (mail == null || !Mail.IsMatch(mail) || !V2pnPartnerLinks.Allowed($"https://{mail[(mail.IndexOf('@') + 1)..]}/", domains)
                    || mail.EndsWith("@t.me", StringComparison.OrdinalIgnoreCase) || mail.EndsWith("@telegram.me", StringComparison.OrdinalIgnoreCase))
                {
                    throw new Mistake($"tab.links.mail is not an address on {domains.FirstOrDefault()}");
                }
            }
            return new V2pnTabLinks(Link("pay"), Link("reserve"), Link("support"), mail, Link("cabinet"));
        }

        private List<V2pnTabPage> Pages(JsonNode? node)
        {
            if (node is not JsonArray { Count: >= 1 and <= MaxPages } array)
            {
                throw new Mistake($"tab.pages needs 1 to {MaxPages} screens");
            }
            var pages = new List<V2pnTabPage>();
            foreach (var (item, i) in array.Select((n, i) => (n, i)))
            {
                var at = $"tab.pages[{i}]";
                var page = Object(item, at);
                Keys(page, ["id", "name", "icon", "blocks"], at);
                var id = NewId(page["id"], pages.Select(p => p.Id), at);
                if (page["blocks"] is not JsonArray { Count: <= MaxBlocks } blocks)
                {
                    throw new Mistake($"{at}.blocks is not a list of up to {MaxBlocks} blocks");
                }
                var list = new List<V2pnTabBlock>();
                foreach (var (block, j) in blocks.Select((n, j) => (n, j)))
                {
                    if (Block(block, list, $"{at}.blocks[{j}]") is { } read)
                    {
                        list.Add(read);
                    }
                }
                // A screen all of whose blocks are newer than this V2pn would open empty.
                if (list.Count == 0 && blocks.Count > 0)
                {
                    continue;
                }
                var name = Words(page["name"], 16, $"{at}.name");
                pages.Add(new V2pnTabPage(id, name is { Length: > 0 } ? name : throw new Mistake($"{at}.name is empty"), OneOf(page["icon"], Icons, $"{at}.icon", "list"), list));
            }
            return pages.Count > 0 ? pages : throw new Mistake("tab.pages has no screen this V2pn can show");
        }

        /// <summary>Null for a block of a newer format that this V2pn does not draw.</summary>
        private V2pnTabBlock? Block(JsonNode? node, List<V2pnTabBlock> before, string at)
        {
            var block = Object(node, at);
            Keys(block, ["id", "kind", "look", "tone", "w", "h", "title", "items", "body", "button", "note", "tap", "src", "art", "lit"], at);
            var id = NewId(block["id"], before.Select(b => b.Id), at);
            var kind = Text(block["kind"]);
            if (kind == null || !V2pnTabKinds.Looks.TryGetValue(kind, out var looks))
            {
                return _newer ? LeaveOut<V2pnTabBlock>() : throw new Mistake($"{at}.kind \"{Clip(kind ?? "")}\" is not a block V2pn has");
            }
            var src = Text(block["src"]);
            if (block["src"] != null && (src == null || !isPicture(src)))
            {
                throw new Mistake($"{at}.src \"{Clip(src ?? "")}\" is not a picture of the pack");
            }
            var look = looks.Count == 0 ? (block["look"] == null || _newer ? null : throw new Mistake($"{at}.look: {kind} has no looks")) : OneOf(block["look"], looks, $"{at}.look", looks[0]);
            if (_format < 2 && (V2pnTabKinds.IsSecond(kind, block["look"] == null ? null : look) || block["art"] != null || block["lit"] != null))
            {
                throw new Mistake($"{at} is of the second format: tab.v has to be 2");
            }
            return new V2pnTabBlock(id, kind, look,
                OneOf(block["tone"], V2pnTabTones.All, $"{at}.tone", V2pnTabTones.Card),
                Int(block["w"], 2, Columns, $"{at}.w"), Int(block["h"], 1, MaxRows, $"{at}.h"))
            {
                Title = Words(block["title"], 60, $"{at}.title"),
                Items = Rows(Words(block["items"], 2000, $"{at}.items")),
                Body = Words(block["body"], 400, $"{at}.body"),
                Button = Words(block["button"], 24, $"{at}.button"),
                Note = Words(block["note"], 40, $"{at}.note"),
                Tap = OneOf(block["tap"], V2pnTabTaps.All, $"{at}.tap", V2pnTabTaps.Cabinet),
                Src = src,
                Art = Drawing(block["art"], false, $"{at}.art"),
                Lit = Drawing(block["lit"], true, $"{at}.lit"),
            };
        }

        /// <summary>Lines of printable ASCII, or of "0" and "1" for the lamps. The spaces at their start are part of the drawing.</summary>
        private static string[] Drawing(JsonNode? node, bool lamps, string at)
        {
            if (node == null)
            {
                return [];
            }
            var lines = Text(node)?.Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd(' ')).ToArray();
            return lines is { Length: <= MaxArtRows } && lines.All(l => l.Length <= MaxArtColumns && l.All(c => lamps ? c is '0' or '1' or ' ' : c is >= ' ' and <= '~'))
                ? lines
                : throw new Mistake($"{at} is not a drawing of up to {MaxArtColumns} by {MaxArtRows} {(lamps ? "zeros and ones" : "ASCII characters")}");
        }

        private T? LeaveOut<T>()
            where T : class
        {
            _leftOut = true;
            return null;
        }

        private static JsonObject Object(JsonNode? node, string at) => node as JsonObject ?? throw new Mistake($"{at} is missing or not a set of fields");

        private void Keys(JsonObject o, string[] known, string at)
        {
            if (o.FirstOrDefault(f => !known.Contains(f.Key)).Key is { } stray)
            {
                if (!_newer)
                {
                    throw new Mistake($"{at}.{Clip(stray)} is not a field V2pn knows");
                }
                _leftOut = true;
            }
        }

        private static string NewId(JsonNode? node, IEnumerable<string> before, string at)
        {
            var id = Text(node);
            return id != null && Id.IsMatch(id) && !before.Contains(id) ? id : throw new Mistake($"{at}.id is not 1 to 20 lowercase letters, digits and dashes, or is there twice");
        }

        private string OneOf(JsonNode? node, IReadOnlyList<string> allowed, string at, string fallback)
        {
            if (node == null)
            {
                return fallback;
            }
            var value = Text(node);
            if (value != null && allowed.Contains(value))
            {
                return value;
            }
            if (!_newer)
            {
                throw new Mistake($"{at} \"{Clip(value ?? "")}\" is not one of {string.Join(", ", allowed)}");
            }
            _leftOut = true;
            return fallback;
        }

        private static int Int(JsonNode? node, int min, int max, string at) =>
            node is JsonValue value && value.TryGetValue<int>(out var n) && n >= min && n <= max ? n : throw new Mistake($"{at} is not a whole number from {min} to {max}");

        private static bool Flag(JsonNode? node, string at) =>
            node == null ? false : node is JsonValue value && value.TryGetValue<bool>(out var on) ? on : throw new Mistake($"{at} is not true or false");

        /// <summary>Words people read: up to <paramref name="max"/> characters, no control characters but the line break, no invisible direction marks.</summary>
        private static string? Words(JsonNode? node, int max, string at)
        {
            if (node == null)
            {
                return null;
            }
            var text = Text(node)?.Replace("\r\n", "\n");
            if (text == null || text.Length > max)
            {
                throw new Mistake($"{at} is not a text of up to {max} characters");
            }
            return text.Any(c => (char.IsControl(c) && c != '\n') || c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069')
                ? throw new Mistake($"{at} has characters that are not text")
                : text.Trim();
        }

        private static string? Text(JsonNode? node) => V2pnPartnerTrust.Text(node);

        private static string Clip(string text) => text.Length <= 40 ? text : text[..40] + "…";
    }
}
