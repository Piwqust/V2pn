using System.Runtime.CompilerServices;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>What the blocks of one tab share: how it looks, what the window says now, and the few things they may ask for.</summary>
internal sealed class TabBoard(V2pnPartner partner, V2pnTab tab, ITabActions actions, Action<string> open)
{
    /// <summary>The graphs go back this many seconds.</summary>
    public const int Seconds = 90;

    public V2pnPartner Partner { get; } = partner;

    public V2pnTab Tab { get; } = tab;

    private readonly TabPaint _on = new(tab.Look, tab.Look.Colors);
    private readonly TabPaint _off = new(tab.Look, tab.Look.Off ?? tab.Look.Colors);

    /// <summary>The light is on: the tab has the colours it has with the VPN (tab.look.off).</summary>
    public bool Lit { get; set; } = tab.Look.Off == null;

    public TabPaint Paint => Lit ? _on : _off;

    public ITabActions Actions { get; } = actions;

    public TabSnapshot Now { get; private set; } = new();

    /// <summary>What the main button does instead of connecting, when connecting cannot help.</summary>
    public V2pnTabDo? Instead { get; private set; }

    /// <summary>Protected, as V2pn's own header would say: on, and nothing wrong with it.</summary>
    public bool Works => Now.Phase == TabPhase.On && !Now.State.Problem;

    /// <summary>The tile of "modes" the person connected by.</summary>
    public string? Task { get; set; }

    public int Tariff { get; set; }

    /// <summary>The servers are racing now: who answers first is connected to.</summary>
    public TabRace? Race { get; private set; }

    /// <summary>Before the provider's chat opens: a drawing of the screen may fly off first.</summary>
    public Action<Action>? Leaving { get; set; }

    /// <summary>One sample a second while the tab is up, so a screen opened later has its graph already.</summary>
    public List<double> Speeds { get; } = [.. Enumerable.Repeat(0d, Seconds)];

    /// <summary>NaN until the first measurement: before it there is nothing to draw, and a zero would be a lie.</summary>
    public List<double> Pings { get; } = [.. Enumerable.Repeat(double.NaN, Seconds)];

    public void Take(TabSnapshot s)
    {
        Now = s;
        Instead = V2pnTabRules.Instead(s.State);
        if (s.Phase == TabPhase.Off)
        {
            Task = null;
        }
        Push(Speeds, s.Phase == TabPhase.Off ? 0 : s.Down);
        Push(Pings, s.Server is { Delay: > 0 } server ? server.Delay : Pings[^1]);
    }

    /// <summary>The graphs' samples go: what was before is not what comes right before the next one.</summary>
    public void Forget()
    {
        for (var i = 0; i < Seconds; i++)
        {
            (Speeds[i], Pings[i]) = (0, double.NaN);
        }
    }

    private static void Push(List<double> list, double value)
    {
        list.RemoveAt(0);
        list.Add(value);
    }

    /// <summary>The main button: connects, disconnects, or does what helps when connecting cannot.</summary>
    public void Toggle()
    {
        if (Instead is { } instead)
        {
            Actions.Do(instead);
        }
        else if (Now.Phase == TabPhase.Off)
        {
            Actions.Do(V2pnTabDo.Connect);
        }
        else
        {
            Actions.Stop();
        }
    }

    /// <summary>A server was chosen: connects through it, or does what helps when connecting cannot.</summary>
    public void Choose(string indexId)
    {
        if (Instead is { } instead)
        {
            Actions.Do(instead);
        }
        else
        {
            Actions.Connect(indexId);
        }
    }

    /// <summary>Tests the provider's best server in each country side by side and connects to the one that answers first.</summary>
    public async void StartRace(Action changed)
    {
        if (Instead is { } instead)
        {
            Actions.Do(instead);
            return;
        }
        var lanes = TabRace.Pick(Now.Servers);
        if (Race != null || lanes.Count == 0)
        {
            return;
        }
        var race = Race = new TabRace(lanes);
        changed();
        try
        {
            await Actions.RaceAsync([.. lanes.Select(v => v.IndexId)], (id, delay) =>
            {
                race.Heard(id, delay);
                changed();
            }, id =>
            {
                race.First = id;
                changed();
            });
        }
        catch (Exception ex)
        {
            Logging.SaveLog("V2pn tab race", ex);
        }
        Race = null;
        changed();
    }

    private readonly Dictionary<string, string?> _said = new(StringComparer.Ordinal);

    /// <summary>Words that change as a cipher does, where the provider asked for it.</summary>
    /// <param name="place">Where they stand: a tile made again in other colours goes on from the words the old one had there.</param>
    public void Cipher(TextBlock block, string? words, string place)
    {
        if (Tab.Look.Cipher && !TabCipher.Knows(block) && _said.TryGetValue(place, out var was))
        {
            block.Text = was;
        }
        _said[place] = words;
        TabCipher.Set(block, words, Tab.Look.Cipher);
    }

    /// <summary>Opens the provider's chat, after whatever leaves the screen before it.</summary>
    public void Chat(Action open)
    {
        if (Leaving != null)
        {
            Leaving(open);
        }
        else
        {
            open();
        }
    }

    /// <summary>Never a second payment while one is open.</summary>
    public void Pay() => Actions.Do(V2pnTabRules.Payment(Now.State) ?? V2pnTabRules.Renew(Now.State) ?? V2pnTabDo.Check);

    /// <summary>The first screen with the servers on it, for the button that names the current one.</summary>
    public bool HasServers => Tab.Pages.Any(p => p.Blocks.Any(b => b.Kind == V2pnTabKinds.Servers));

    public void OpenServers()
    {
        if (Tab.Pages.FirstOrDefault(p => p.Blocks.Any(b => b.Kind == V2pnTabKinds.Servers)) is { } page)
        {
            open(page.Id);
        }
    }
}

/// <summary>A test of the servers side by side, as a race: the answers are the real ones, as they come in.</summary>
internal sealed class TabRace(IReadOnlyList<TabServer> lanes)
{
    private const int Most = 10;

    private readonly Dictionary<string, (int Delay, double At, double From)> _answers = new(StringComparer.Ordinal);
    private readonly double _since = Seconds;

    private static double Seconds => Environment.TickCount64 / 1000d;

    public IReadOnlyList<TabServer> Lanes { get; } = lanes;

    /// <summary>The one that won; null while they run.</summary>
    public string? First { get; set; }

    /// <summary>
    /// One server of each country, the quickest known first; those that did not answer last time only where nothing else
    /// is left. Servers that name no country ("VLESS-8443", a server for mobile internet) race where no country is
    /// named, and a pool, which is of no one country, only against other pools.
    /// </summary>
    public static List<TabServer> Pick(IReadOnlyList<TabServer> servers)
    {
        static int Order(TabServer v) => v.Delay > 0 ? v.Delay : v.Delay == 0 ? 100_000 : 200_000;
        var placed = servers.Where(v => v.Code is not (null or "EU")).ToList();
        var single = servers.Where(v => v.Pool == null).ToList();
        return [.. (placed.Count > 1 ? placed : single.Count > 1 ? single : servers).OrderBy(Order).DistinctBy(v => v.Code ?? v.Key).Take(Most)];
    }

    /// <summary>The answer in ms; below 0 for none, 0 while it is awaited.</summary>
    public int Answer(string indexId) => _answers.TryGetValue(indexId, out var answer) ? answer.Delay : 0;

    public void Heard(string indexId, int delay) => _answers.TryAdd(indexId, (delay == 0 ? -1 : delay, Seconds, Ran(indexId)));

    /// <summary>How far it has run, 0 to 1. Who has not answered yet comes ever nearer to the end and never reaches it.</summary>
    public double Ran(string indexId)
    {
        if (_answers.TryGetValue(indexId, out var answer))
        {
            var k = Math.Clamp((Seconds - answer.At) / 0.25, 0, 1);
            return answer.Delay > 0 ? answer.From + ((1 - answer.From) * k) : answer.From * (1 - k);
        }
        // Each at a pace of its own, or they would run as one.
        var pace = 1.6 + ((string.GetHashCode(indexId, StringComparison.Ordinal) & int.MaxValue) % 100 / 60d);
        return 0.9 * (1 - Math.Exp(-(Seconds - _since) / pace));
    }
}

/// <summary>One tile. It takes the size the grid gives it and sets its letters by it, like a container query does.</summary>
internal abstract class TabBlock : Border
{
    private Size _fitted;
    private Control? _remark;

    protected TabBlock(TabBoard board, V2pnTabBlock spec)
    {
        Board = board;
        Spec = spec;
        Fill = board.Paint.Fill(spec.Tone);
        ClipToBounds = true;
        CornerRadius = new CornerRadius(Fill.Bare ? 0 : board.Paint.Radius);
        Background = Fill.Bare ? null : TabPaint.B(Fill.Ground);
        if (board.Paint.Lines && spec.Tone == V2pnTabTones.Card)
        {
            BoxShadow = BoxShadows.Parse($"inset 0 0 0 1 {Fill.Line.Hex}");
        }
        Avalonia.Automation.AutomationProperties.SetName(this, spec.Title ?? string.Empty);
    }

    public V2pnTabBlock Spec { get; }

    protected TabBoard Board { get; }

    protected TabFill Fill { get; }

    protected TabPaint Paint => Board.Paint;

    protected double Pad => Fill.Bare ? 0 : 18;

    protected Thickness Around => new(Pad);

    public virtual void Update(TabSnapshot s)
    {
    }

    /// <summary>What the person did here (a search, an open answer), for the same tile made again in other colours.</summary>
    public virtual object? Kept
    {
        get => null;
        set { }
    }

    /// <summary>Words that change as a cipher does, where the provider asked for it.</summary>
    protected void Cipher(TextBlock block, string? words, [CallerArgumentExpression(nameof(block))] string place = "") =>
        Board.Cipher(block, words, $"{RuntimeHelpers.GetHashCode(Spec)} {place}");

    /// <summary>Sets what depends on the tile's size; called before it is measured with a new one.</summary>
    protected virtual void Fit(double width, double height)
    {
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (availableSize != _fitted && !double.IsInfinity(availableSize.Width) && !double.IsInfinity(availableSize.Height))
        {
            _fitted = availableSize;
            // In a narrow tile the title stays whole and the remark opposite it goes.
            _remark?.MaxWidth = availableSize.Width < 330 ? 0 : double.PositiveInfinity;
            Fit(availableSize.Width, availableSize.Height);
        }
        return base.MeasureOverride(availableSize);
    }

    /// <summary>The same letters again, e.g. after the words became longer.</summary>
    protected void FitAgain()
    {
        if (_fitted.Width > 0)
        {
            Fit(_fitted.Width, _fitted.Height);
        }
    }

    // ---- parts ----

    protected TextBlock Say(string? text, double size = 14, FontWeight weight = FontWeight.Normal, bool muted = false, bool wrap = false) =>
        TabParts.Words(text, size, muted ? Fill.Muted : Fill.Ink, Paint.Text, weight, wrap);

    /// <summary>A heading or a number, in the provider's second family.</summary>
    protected TextBlock Head(string? text, double size, bool wrap = false) =>
        TabParts.Words(text, size, Fill.Ink, Paint.Head, FontWeight.SemiBold, wrap);

    protected Button Press(Control content, Action run, string? name = null, double radius = 8) => TabParts.Press(content, run, name, radius, Fill.Ink);

    protected TabPush Push(string label, Action run, double height = 44, double size = 14)
    {
        var push = new TabPush(Paint, label, run, height, size, Fill.Ink);
        push.Fill(Fill.Accent, Fill.OnAccent);
        return push;
    }

    protected Border Line() => new() { Height = 1, Background = TabPaint.B(Fill.Line) };

    /// <summary>The tile's title and, opposite it, a small remark; null when there is neither.</summary>
    protected Control? Top(string? title, Control? right = null)
    {
        if (title.IsNullOrEmpty() && right == null)
        {
            return null;
        }
        var head = Head(title, 15);
        var grid = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12, Margin = new Thickness(0, 0, 0, 12), Children = { head } };
        if (right != null)
        {
            _remark = right;
            Grid.SetColumn(right, 1);
            right.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(right);
        }
        return grid;
    }

    /// <summary>Title, body over the rest of the height, and what stands at the foot.</summary>
    protected DockPanel Column(Control? top, Control? foot, Control body)
    {
        var dock = new DockPanel { Margin = Around };
        if (top != null)
        {
            DockPanel.SetDock(top, Dock.Top);
            dock.Children.Add(top);
        }
        if (foot != null)
        {
            DockPanel.SetDock(foot, Dock.Bottom);
            dock.Children.Add(foot);
        }
        dock.Children.Add(body);
        return dock;
    }

    /// <summary>What V2pn cannot show without the provider: said plainly, with the way to the provider's site when there is one.</summary>
    protected Control Away(string text)
    {
        var words = Say(text, 15, muted: true, wrap: true);
        words.VerticalAlignment = VerticalAlignment.Top;
        words.HorizontalAlignment = HorizontalAlignment.Left;
        words.MaxWidth = 460;
        Control? foot = null;
        if (Board.Tab.Links.Cabinet != null)
        {
            var push = Push(L.TabCabinet, () => Board.Actions.Do(V2pnTabDo.Cabinet));
            push.View.HorizontalAlignment = HorizontalAlignment.Left;
            foot = push.View;
        }
        return Column(Top(Spec.Title), foot, words);
    }

    /// <summary>A small thing's corners: never rounder than the provider's own.</summary>
    protected CornerRadius Corner(double most) => Paint.Corner(most);

    protected static void Set(TextBlock block, string? text)
    {
        if (block.Text != text)
        {
            block.Text = text;
        }
    }

    /// <summary>"62,4 ГБ" with a small unit on the same line of letters, the whole of it no wider than <paramref name="width"/>.</summary>
    /// <param name="words">Words after the number in the tile's ordinary letters, instead of a unit of its own.</param>
    protected void Number(TextBlock block, string text, double size, double width, string? words = null)
    {
        var cut = words == null ? text.LastIndexOf(' ') : -1;
        var (number, unit) = words != null ? (text, words.Length == 0 ? string.Empty : "\u2002" + words)
            : cut > 0 && !char.IsDigit(text[cut + 1]) ? (text[..cut], text[cut..]) : (text, string.Empty);
        double Wide(string t, FontFamily family, FontWeight weight, double s) => t.Length == 0 ? 0 : new FormattedText(t, CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, weight), s, null).WidthIncludingTrailingWhitespace;
        var small = words == null ? Wide(unit, Paint.Head, FontWeight.SemiBold, size * UnitShare) : Wide(unit, Paint.Text, FontWeight.Normal, 14);
        var wide = Wide(number, Paint.Head, FontWeight.SemiBold, size);
        var room = words == null ? width : Math.Max(width * 0.4, width - small);
        var all = words == null ? wide + small : wide;
        var fit = all > room && all > 0 ? Math.Max(12, Math.Floor(size * room / all)) : size;
        var key = (number, unit, fit);
        if (Equals(block.Tag, key))
        {
            return;
        }
        block.Tag = key;
        block.Text = null;
        block.Inlines ??= [];
        block.Inlines.Clear();
        block.Inlines.Add(new Avalonia.Controls.Documents.Run(number) { FontSize = fit });
        if (unit.Length > 0)
        {
            block.Inlines.Add(words == null
                ? new Avalonia.Controls.Documents.Run(unit) { FontSize = fit * UnitShare }
                : new Avalonia.Controls.Documents.Run(unit) { FontSize = 14, FontFamily = Paint.Text, FontWeight = FontWeight.Normal, Foreground = TabPaint.B(Fill.Muted) });
        }
    }

    private const double UnitShare = 0.5;
}

/// <summary>A filled button whose words and colours change with the state while it stays the same button.</summary>
internal sealed class TabPush
{
    private readonly Border _ground;
    private readonly TextBlock _text;
    private V2pnColor? _bg;
    private V2pnColor? _fg;

    public TabPush(TabPaint paint, string label, Action run, double height, double size, V2pnColor ring)
    {
        _text = TabParts.Words(label, size, V2pnColor.Black, paint.Text, FontWeight.SemiBold);
        _text.HorizontalAlignment = HorizontalAlignment.Center;
        _ground = new Border { Height = height, Padding = new Thickness(22, 0), CornerRadius = paint.Corner(height / 2), Child = _text };
        View = TabParts.Press(_ground, run, label, _ground.CornerRadius.TopLeft, ring);
    }

    public Button View { get; }

    public double Height
    {
        get => _ground.Height;
        set => _ground.Height = value;
    }

    public string Label
    {
        get => _text.Text ?? string.Empty;
        set
        {
            if (_text.Text != value)
            {
                _text.Text = value;
                Avalonia.Automation.AutomationProperties.SetName(View, value);
            }
        }
    }

    public void Fill(V2pnColor ground, V2pnColor ink)
    {
        if (_bg != ground)
        {
            _bg = ground;
            _ground.Background = TabPaint.B(ground);
        }
        if (_fg != ink)
        {
            _fg = ink;
            _text.Foreground = TabPaint.B(ink);
        }
    }
}

/// <summary>V2pn's words for what its rules decided (V2pnTabRules).</summary>
internal static class TabSay
{
    public static string Date(long unix)
    {
        var day = DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(unix, 0, 253_402_300_799)).LocalDateTime;
        // The year only where the day alone would be taken for another one: "7 января" in December is next month.
        return day.ToString(Math.Abs((day - DateTime.Now).TotalDays) < 300 ? "d MMMM" : "d MMMM yyyy", CultureInfo.CurrentUICulture);
    }

    /// <summary>The label of V2pn's button in the main place, where it stands for Connect.</summary>
    public static string MainLabel(V2pnTabDo what, TabSnapshot s, V2pnTabWords words) => what switch
    {
        V2pnTabDo.Connect => words.Go,
        V2pnTabDo.Check => s.State.Payment == V2pnTabPayment.Late ? L.TabCheckPayment : L.TabCheckAgain,
        V2pnTabDo.ReopenPayment => L.TabOpenPayment,
        _ => Small(what, s, words, null),
    };

    /// <summary>The label in the line over the screens.</summary>
    public static string Small(V2pnTabDo what, TabSnapshot s, V2pnTabWords words, V2pnTabSays? says) => what switch
    {
        V2pnTabDo.Connect => says == V2pnTabSays.Elsewhere ? L.TabSwitchHere : words.Go,
        V2pnTabDo.Pay => L.TabRenew,
        V2pnTabDo.ReopenPayment => L.TabReopen,
        V2pnTabDo.StopWaiting => L.TabStopWaiting,
        V2pnTabDo.Cabinet => L.TabCabinet,
        V2pnTabDo.Support => L.TabWrite,
        V2pnTabDo.Check => says is V2pnTabSays.Over or V2pnTabSays.OutOfTraffic ? L.TabAlreadyPaid : says == V2pnTabSays.PaymentLate ? L.TabCheck : L.TabCheckAgain,
        V2pnTabDo.SignIn => s.State.Sub == V2pnTabSub.Guest ? L.TabSignIn : L.TabSignInAgain,
        V2pnTabDo.Hide => L.TabHide,
        V2pnTabDo.UpdateApp => L.TabUpdateApp,
        V2pnTabDo.AppFix => s.ProblemFix ?? L.TabCheckAgain,
        _ => string.Empty,
    };

    /// <summary>What stands in the place of "Connected" when connecting cannot help.</summary>
    public static string Big(TabSnapshot s) => !s.State.Online ? L.TabBigOffline : s.State.Sub switch
    {
        V2pnTabSub.Guest or V2pnTabSub.LinkGone => L.TabBigSignIn,
        V2pnTabSub.Paused => L.TabBigPaused,
        V2pnTabSub.DeviceRefused => L.TabBigRefused,
        V2pnTabSub.Over => L.TabBigOver,
        V2pnTabSub.OutOfTraffic => L.TabBigOut,
        V2pnTabSub.DeviceLimit => L.TabBigLimit,
        _ => L.Unprotected,
    };

    public static (string Title, string? Text) Notice(V2pnTabSays says, TabSnapshot s, string provider)
    {
        var info = s.Info;
        switch (says)
        {
            case V2pnTabSays.Offline:
                return (L.TabOffline, L.TabOfflineText);
            case V2pnTabSays.PaymentArrived:
                return (info is { Expire: > 0 } ? string.Format(L.TabPaidUntil, Date(info.Expire)) : L.TabPaid, s.State.Connected ? null : L.TabPaidText);
            case V2pnTabSays.WaitingForPayment:
                return (L.TabWaiting, L.TabWaitingText);
            case V2pnTabSays.PaymentLate:
                return (L.TabLate, L.TabLateText);
            case V2pnTabSays.LinkGone:
                return (L.TabLinkGone, L.TabLinkGoneText);
            case V2pnTabSays.Paused:
                // A provider that says nothing of the term and the traffic gets no promise about them.
                return (string.Format(L.TabPaused, provider), info is { Expire: > 0 } or { Total: > 0 } ? L.TabPausedText : L.TabPausedPlain);
            case V2pnTabSays.DeviceRefused:
                return (string.Format(L.TabRefused, provider), L.TabRefusedText);
            case V2pnTabSays.Over:
                return (string.Format(L.TabOver, Date(info?.Expire ?? 0)), s.State.Connected ? L.TabOverOnText : s.State.Elsewhere ? null : L.TabOverText);
            case V2pnTabSays.OutOfTraffic:
                return (string.Format(L.TabOut, Fmt.Bytes(info?.Total ?? 0)), L.TabOutText);
            case V2pnTabSays.DeviceLimit:
                return (L.TabLimit, L.TabLimitText);
            case V2pnTabSays.Problem:
                return (s.ProblemTitle ?? L.Unprotected, s.ProblemText);
            case V2pnTabSays.EndsSoon:
                var end = DateTimeOffset.FromUnixTimeSeconds(info?.Expire ?? 0).LocalDateTime;
                // Counted by the calendar: "tomorrow" is the next day, however few hours away.
                return ((end.Date - DateTime.Now.Date).Days switch
                {
                    <= 0 => L.TabEndsToday,
                    1 => string.Format(L.TabEndsTomorrow, Date(info!.Expire)),
                    var days => L.TabEndsIn(days, Date(info!.Expire)),
                }, null);
            case V2pnTabSays.LowTraffic:
                return (string.Format(L.TabLow, Fmt.Bytes(Left(info)), Fmt.Bytes(info?.Total ?? 0)), null);
            case V2pnTabSays.Stale:
                var at = DateTimeOffset.FromUnixTimeSeconds(info?.LastGoodTime ?? 0).LocalDateTime;
                return (string.Format(L.TabStale, at.Date == DateTime.Now.Date ? at.ToString("t", CultureInfo.CurrentUICulture) : Date(info?.LastGoodTime ?? 0)), L.TabStaleText);
            case V2pnTabSays.Elsewhere:
                return (L.TabElsewhere, L.TabElsewhereText);
            case V2pnTabSays.LocalOnly:
                return (L.TabLocalOnly, s.ProblemText);
            default:
                return (L.TabNeedsNewer, null);
        }
    }

    public static long Left(SubInfoItem? info) => info == null ? 0 : Math.Max(0, info.Total - info.Upload - info.Download);

    public static string Ping(int delay) => delay switch
    {
        > 0 => $"{delay} {L.TabMs}",
        < 0 => L.TabNoAnswer,
        _ => L.TabNotMeasured,
    };

    /// <summary>"4:05", "1:12:40".</summary>
    public static string Time(DateTime? since) => since is not { } at ? "—" : (DateTime.Now - at) is var t && t.TotalHours >= 1
        ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
        : $"{(DateTime.Now - at).Minutes}:{(DateTime.Now - at).Seconds:00}";
}
