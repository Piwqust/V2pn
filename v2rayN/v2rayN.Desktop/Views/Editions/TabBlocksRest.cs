using Avalonia.Animation;
using Avalonia.Layout;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

// The blocks of a provider's tab about the subscription, and the ones made of the provider's own words.

/// <summary>The plan: how long it lasts, how much is left, and the one button that helps now.</summary>
internal sealed class TabPlanBlock : TabBlock
{
    private readonly TextBlock _name;
    private readonly TextBlock _until;
    private readonly TextBlock _days;
    private readonly TextBlock _left;
    private readonly TabBar _bar;
    private readonly TabPush _push;
    private V2pnTabDo? _does;
    private double _size = 34;
    private double _width = 260;
    private double _height = 200;

    public TabPlanBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _name = Head(spec.Title ?? board.Partner.Name, 15);
        _until = Say(null, muted: true);
        _days = Head("—", 34);
        _days.VerticalAlignment = VerticalAlignment.Bottom;
        _left = Say(null, muted: true);
        _bar = new TabBar(Fill);
        _push = Push(L.TabRenew, () =>
        {
            if (_does is { } what)
            {
                Board.Actions.Do(what);
            }
        });
        var top = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12, Children = { _name, _until } };
        Grid.SetColumn(_until, 1);
        var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 10, Children = { _days, _bar, _left } };
        _push.View.VerticalAlignment = VerticalAlignment.Bottom;
        Child = Column(top, _push.View, mid);
    }

    protected override void Fit(double width, double height)
    {
        (_width, _height) = (width, height);
        _size = Math.Clamp(Math.Min(width, height) * 0.17, 26, 46);
        _days.Tag = null;
        Update(Board.Now);
    }

    public override void Update(TabSnapshot s)
    {
        var now = DateTimeOffset.Now;
        var info = s.Info is { HasUserInfo: true } told ? told : null;
        var days = V2pnTabRules.DaysOf(info, now);
        var over = info is { Expire: > 0 } && info.Expire <= now.ToUnixTimeSeconds();
        Set(_name, Spec.Title ?? s.Plan ?? Board.Partner.Name);
        Set(_until, days != null && !over ? string.Format(L.TabUntil, TabSay.Date(info!.Expire)) : null);
        var (big, word) = info == null ? (L.TabUnknownTerm, L.TabUnknownTermText)
            : over ? (L.TabEnded, null)
            : days == null ? (L.TabEndless, null)
            : (days.Value.ToString(CultureInfo.CurrentCulture), L.TabDaysRemain(days.Value));
        var isNumber = days != null && !over;
        Number(_days, isNumber ? big : big.Replace(' ', '\u00A0'), isNumber ? _size : Math.Clamp(_width * 0.11, 20, 36), _width - (2 * Pad), isNumber ? word : string.Empty);
        // What is left of the traffic is no news once the term is over.
        var share = over ? null : V2pnTabRules.LeftOf(info);
        _bar.IsVisible = share != null && _height >= 190;
        _left.IsVisible = (share != null || (!isNumber && word != null)) && _height >= 220;
        _bar.Share = share ?? 0;
        Set(_left, share != null ? string.Format(L.TabLow, Fmt.Bytes(TabSay.Left(info)), Fmt.Bytes(info!.Total)) : word);

        // A payment on its way first, then what helps with the trouble, then the ordinary renewal.
        var renew = V2pnTabRules.Renew(s.State);
        _does = V2pnTabRules.Payment(s.State) ?? (Board.Instead is { } instead && instead != V2pnTabDo.Check ? instead : renew);
        _push.View.IsVisible = _does != null;
        if (_does is { } what)
        {
            _push.Label = what == V2pnTabDo.Pay && Board.Instead == null ? days == null ? L.TabChangePlan : Spec.Button ?? L.TabRenew : TabSay.MainLabel(what, s, Board.Tab.Words);
        }
    }
}

/// <summary>The provider's price list. The price in the tab is the provider's word; what is paid is on its site.</summary>
internal sealed class TabTariffsBlock : TabBlock
{
    private readonly List<Border> _cards = [];
    private readonly List<(TextBlock Name, TextBlock Price, TextBlock Note)> _words = [];
    private readonly Grid? _row;
    private readonly TabPush? _push;

    public TabTariffsBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        if (board.Tab.Links.Pay == null || spec.Items.Count == 0)
        {
            Child = Away(L.TabTariffsAway);
            return;
        }
        var row = new Grid { Margin = new Thickness(0, 0, 0, 12), ColumnSpacing = 8 };
        foreach (var (item, i) in spec.Items.Take(5).Select((r, i) => (r, i)))
        {
            var name = Say(item[0]);
            var price = Head(item.ElementAtOrDefault(1), 21);
            var note = Say(item.ElementAtOrDefault(2), muted: true, wrap: true);
            var grid = new Grid { RowDefinitions = new("Auto,*,Auto"), Children = { name, price, note } };
            var card = new Border { Padding = new Thickness(14, 12), CornerRadius = Corner(20), Child = grid };
            _cards.Add(card);
            _words.Add((name, price, note));
            var at = i;
            var press = Press(card, () =>
            {
                Board.Tariff = at;
                PaintCards();
            }, $"{item[0]}, {item.ElementAtOrDefault(1)}", card.CornerRadius.TopLeft);
            press.VerticalAlignment = VerticalAlignment.Stretch;
            row.Children.Add(press);
        }
        _row = row;
        Lay(side: true);
        _push = Push(spec.Button ?? L.TabGoToPayment, board.Pay);
        _push.View.HorizontalAlignment = HorizontalAlignment.Left;
        Child = Column(Top(spec.Title, Say(spec.Note ?? L.TabExactPrice, muted: true)), _push.View, row);
        PaintCards();
    }

    protected override void Fit(double width, double height)
    {
        if (_cards.Count > 0)
        {
            Lay(side: (width - (2 * Pad)) / _cards.Count >= 125);
        }
    }

    private bool? _side;

    /// <summary>Cards side by side, or lines one under another where a card would be too narrow for its words.</summary>
    private void Lay(bool side)
    {
        if (_row == null || _side == side)
        {
            return;
        }
        _side = side;
        _row.ColumnDefinitions.Clear();
        _row.RowDefinitions.Clear();
        _row.RowSpacing = side ? 0 : 6;
        for (var i = 0; i < _cards.Count; i++)
        {
            if (side)
            {
                _row.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            }
            else
            {
                _row.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
            }
            Grid.SetColumn(_row.Children[i], side ? i : 0);
            Grid.SetRow(_row.Children[i], side ? 0 : i);
            var (name, price, note) = _words[i];
            var grid = (Grid)_cards[i].Child!;
            grid.RowDefinitions = new(side ? "Auto,*,Auto" : "Auto,Auto");
            grid.ColumnDefinitions = new(side ? "*" : "*,Auto");
            grid.VerticalAlignment = side ? VerticalAlignment.Stretch : VerticalAlignment.Center;
            Grid.SetRow(price, side ? 1 : 0);
            Grid.SetColumn(price, side ? 0 : 1);
            Grid.SetRowSpan(price, side ? 1 : 2);
            Grid.SetRow(note, side ? 2 : 1);
            price.FontSize = side ? 21 : 17;
            note.TextWrapping = side ? TextWrapping.Wrap : TextWrapping.NoWrap;
            note.TextTrimming = side ? TextTrimming.None : TextTrimming.CharacterEllipsis;
            _cards[i].Padding = side ? new Thickness(14, 12) : new Thickness(12, 4);
        }
    }

    private void PaintCards()
    {
        for (var i = 0; i < _cards.Count; i++)
        {
            var on = i == Math.Min(Board.Tariff, _cards.Count - 1);
            _cards[i].Background = on ? Brushes.Transparent : TabPaint.B(Fill.Soft);
            _cards[i].BoxShadow = on ? BoxShadows.Parse($"inset 0 0 0 2.5 {Fill.Ink.Hex}") : default;
        }
    }

    public override void Update(TabSnapshot s)
    {
        if (_push != null)
        {
            _push.Label = V2pnTabRules.Payment(s.State) is { } open ? TabSay.MainLabel(open, s, Board.Tab.Words) : Spec.Button ?? L.TabGoToPayment;
        }
    }
}

/// <summary>How much was spent each of the last two weeks, from what the provider reports.</summary>
internal sealed class TabUsageBlock : TabBlock
{
    private readonly Grid _bars = new() { ColumnSpacing = 6 };
    private readonly TextBlock _sum;
    private readonly TextBlock _none;
    private IReadOnlyList<(DateOnly Day, long Bytes)>? _shown;
    private bool _tight;

    public TabUsageBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _sum = Say(null, muted: true);
        _none = Say(null, 15, muted: true, wrap: true);
        _none.VerticalAlignment = VerticalAlignment.Top;
        _none.HorizontalAlignment = HorizontalAlignment.Left;
        _none.MaxWidth = 460;
        Child = Column(Top(spec.Title, _sum), null, new Panel { Children = { _bars, _none } });
    }

    protected override void Fit(double width, double height)
    {
        if (_tight != width < 420)
        {
            _tight = width < 420;
            _bars.ColumnSpacing = _tight ? 3 : 6;
            _shown = null;
            Update(Board.Now);
        }
    }

    public override void Update(TabSnapshot s)
    {
        Set(_none, s.Info is { HasUserInfo: true } ? L.TabUsageSoon : L.TabUsageNone);
        if (_shown != null && _shown.SequenceEqual(s.Usage))
        {
            return;
        }
        _shown = s.Usage;
        _none.IsVisible = s.Usage.Count == 0;
        _bars.IsVisible = s.Usage.Count > 0;
        Set(_sum, s.Usage.Count == 0 ? null : string.Format(L.TabUsage14, Fmt.Bytes(s.Usage.Sum(d => d.Bytes))));
        _bars.Children.Clear();
        _bars.ColumnDefinitions.Clear();
        var top = Math.Max(1, s.Usage.Count == 0 ? 1 : s.Usage.Max(d => d.Bytes));
        foreach (var ((day, bytes), i) in s.Usage.Select((d, i) => (d, i)))
        {
            _bars.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            var last = i == s.Usage.Count - 1;
            var bar = new TabColumn((double)bytes / top) { Child = new Border { Background = TabPaint.B(last ? Fill.Accent : Fill.Step), CornerRadius = new CornerRadius(Math.Min(6, Paint.Radius), Math.Min(6, Paint.Radius), 0, 0) } };
            var name = Say(day.Day.ToString(CultureInfo.CurrentCulture), _tight ? 10 : 12, muted: true);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 6, 0, 0);
            DockPanel.SetDock(name, Dock.Bottom);
            var cell = new DockPanel { Background = Brushes.Transparent, Children = { name, bar } };
            ToolTip.SetTip(cell, $"{day.ToString("d MMMM", CultureInfo.CurrentUICulture)}: {Fmt.Bytes(bytes)}");
            Grid.SetColumn(cell, i);
            _bars.Children.Add(cell);
        }
    }
}

/// <summary>Stands its child on the floor, as tall as its share of the room (and never quite gone).</summary>
internal sealed class TabColumn(double share) : Decorator
{
    protected override Size MeasureOverride(Size availableSize)
    {
        Child?.Measure(availableSize);
        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var height = Math.Min(finalSize.Height, Math.Max(4, finalSize.Height * Math.Clamp(share, 0, 1)));
        Child?.Arrange(new Rect(0, finalSize.Height - height, finalSize.Width, height));
        return finalSize;
    }
}

/// <summary>The devices are the provider's to tell: until V2pn can ask it, the block is the way to its site.</summary>
internal sealed class TabDevicesBlock : TabBlock
{
    public TabDevicesBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec) => Child = Away(L.TabDevicesAway);
}

/// <summary>Large tiles by what the person is going to do: each goes to a country, a purpose or the fastest server.</summary>
internal sealed class TabModesBlock : TabBlock
{
    private readonly List<(string Name, string? Says, Border Ground, TextBlock Text, V2pnColor Ring)> _tiles = [];
    private readonly Control? _top;
    private readonly List<(TabIcon Icon, TextBlock Name)> _sized = [];

    public TabModesBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _top = Top(spec.Title);
        var grid = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = Paint.Gap, RowSpacing = Paint.Gap };
        foreach (var (item, i) in spec.Items.Take(6).Select((r, i) => (r, i)))
        {
            if (i % 2 == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
            }
            // On a tile of the same colour the mode would have no edges.
            var f = Paint.Turn(i);
            if (f.Ground == Fill.Ground && !Fill.Bare)
            {
                f = Fill with { Ground = Fill.Soft };
            }
            var icon = new TabIcon(V2pnTabReader.Icons.Contains(item.ElementAtOrDefault(1) ?? "") ? item[1] : "all", 36, f.Ink, 1.8) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            var name = TabParts.Words(item[0], 20, f.Ink, Paint.Head, FontWeight.SemiBold);
            var says = TabParts.Words(item.ElementAtOrDefault(3), 14, f.Muted, Paint.Text, wrap: true);
            var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Bottom, Children = { name, says } };
            var ground = new Border { Background = TabPaint.B(f.Ground), CornerRadius = new CornerRadius(Paint.Radius), Padding = new Thickness(20), Child = new Panel { Children = { icon, text } } };
            var place = item.ElementAtOrDefault(2) is { Length: > 0 } p ? p : V2pnTabTaps.Best;
            var press = Press(ground, () => Run(item[0], place), item[0], Paint.Radius);
            press.VerticalAlignment = VerticalAlignment.Stretch;
            Grid.SetColumn(press, i % 2);
            Grid.SetRow(press, i / 2);
            grid.Children.Add(press);
            _tiles.Add((item[0], item.ElementAtOrDefault(3), ground, says, f.Ink));
            _sized.Add((icon, name));
        }
        Child = Column(_top, null, grid);
    }

    private void Run(string name, string place)
    {
        if (Board.Instead is { } instead)
        {
            Board.Actions.Do(instead);
            return;
        }
        Board.Task = name;
        if (place == V2pnTabTaps.Best)
        {
            Board.Actions.ConnectBest();
        }
        else
        {
            Board.Actions.ConnectIn(place);
        }
    }

    protected override void Fit(double width, double height)
    {
        foreach (var (icon, name) in _sized)
        {
            icon.Width = icon.Height = Math.Clamp(Math.Min(width, height) * 0.1, 26, 48);
            name.FontSize = Math.Clamp(width * 0.04, 17, 25);
        }
    }

    public override void Update(TabSnapshot s)
    {
        foreach (var (name, says, ground, text, ring) in _tiles)
        {
            var on = Board.Task == name && s.Phase != TabPhase.Off;
            ground.BoxShadow = on ? BoxShadows.Parse($"inset 0 0 0 4 {ring.Hex}") : default;
            Set(text, on ? s.Phase == TabPhase.Wait ? Board.Tab.Words.Wait : Board.Tab.Words.On : says);
        }
    }
}

/// <summary>The provider's news: what its panel announces now, then the lines of its pack.</summary>
internal sealed class TabNewsBlock : TabBlock
{
    private readonly StackPanel _list = new() { Spacing = 12 };
    private string? _announce = string.Empty;

    public TabNewsBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec) => Child = Column(Top(spec.Title), null, TabParts.Scroll(_list));

    public override void Update(TabSnapshot s)
    {
        if (_announce == s.Announce)
        {
            return;
        }
        _announce = s.Announce;
        _list.Children.Clear();
        foreach (var (when, text) in (s.Announce.IsNullOrEmpty() ? [] : new[] { (L.TabNow, s.Announce!) })
                     .Concat(Spec.Items.Select(r => r.Count > 1 ? (r[0], r[1]) : (string.Empty, r[0]))))
        {
            var row = new StackPanel();
            if (when.Length > 0)
            {
                row.Children.Add(Say(when, muted: true));
            }
            row.Children.Add(Say(text, wrap: true));
            _list.Children.Add(row);
        }
        if (_list.Children.Count == 0)
        {
            _list.Children.Add(Say(L.TabNoNews, muted: true));
        }
    }
}

/// <summary>Five checks in order; the first that fails names the trouble and the button offers what helps.</summary>
internal sealed class TabDiagBlock : TabBlock
{
    private readonly List<(Border Row, Border Mark, TabIcon Ok, TabIcon No, TextBlock Text)> _rows = [];
    private readonly TabPush _push;
    private Check _check;

    /// <summary>One run of the checks. Colours that change with the VPN make the tile anew in the middle of it: the run goes on and shows in the new tile.</summary>
    private sealed class Check
    {
        public int Passed { get; set; } = -1;
        public int? Failed { get; set; }
        public bool Running { get; set; }
        public required TabDiagBlock Tile { get; set; }
    }

    private int _passed { get => _check.Passed; set => _check.Passed = value; }
    private int? _failed { get => _check.Failed; set => _check.Failed = value; }
    private bool _running { get => _check.Running; set => _check.Running = value; }

    public TabDiagBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _check = new Check { Tile = this };
        var list = new StackPanel();
        foreach (var name in new[] { L.TabDiagInternet, L.TabDiagSub, L.TabDiagServers, L.TabDiagNames, L.TabDiagSites })
        {
            var ok = new TabIcon("ok", 14, Fill.OnAccent, 3) { HorizontalAlignment = HorizontalAlignment.Center, IsVisible = false };
            var no = new TabIcon("cross", 14, V2pnColor.Parse("#200506"), 3) { HorizontalAlignment = HorizontalAlignment.Center, IsVisible = false };
            var mark = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Center, Child = new Panel { Children = { ok, no } } };
            var text = Say(name, wrap: true);
            Grid.SetColumn(text, 1);
            var row = new Border { BorderBrush = TabPaint.B(Fill.Line), BorderThickness = new Thickness(0, _rows.Count == 0 ? 0 : 1, 0, 0), Child = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 12, Children = { mark, text } } };
            _rows.Add((row, mark, ok, no, text));
            list.Children.Add(row);
        }
        _push = Push(L.TabCheck, Run);
        _list = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 10, 0, 0) };
        Child = _usual = Column(Top(spec.Title), _list, TabParts.Scroll(list));
        _list.Content = _push.View;
        if (spec.Look == "chain")
        {
            Chain(spec.Title ?? L.TabChainTitle);
        }
        Show();
    }

    private readonly Control _usual;
    private readonly ContentControl _list;

    // ---- the same checks as a chain ----

    private readonly List<(TextBlock Name, TextBlock Says)> _steps = [];
    private TabChain? _chain;
    private Control? _whole;
    private ContentControl? _button;
    private TextBlock? _verdict;

    private void Chain(string title)
    {
        _chain = new TabChain(Fill);
        _verdict = Say(L.TabChainHint, muted: true);
        _button = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        var head = new Grid { ColumnDefinitions = new("Auto,*,Auto"), ColumnSpacing = 18, Margin = new Thickness(0, 0, 0, 8), Children = { Head(title, 20), _verdict, _button } };
        Grid.SetColumn(_verdict, 1);
        Grid.SetColumn(_button, 2);
        var foot = new Grid { ColumnDefinitions = new("*,*,*,*,*"), Margin = new Thickness(0, 6, 0, 0) };
        foreach (var (station, i) in L.TabChain.Select((s, i) => (s, i)))
        {
            var (name, says) = (Say(station.Name, weight: FontWeight.SemiBold), Say(" ", 13, muted: true));
            name.HorizontalAlignment = says.HorizontalAlignment = HorizontalAlignment.Center;
            var cell = new StackPanel { Children = { name, says } };
            Grid.SetColumn(cell, i);
            foot.Children.Add(cell);
            _steps.Add((name, says));
        }
        _whole = Column(head, foot, _chain);
    }

    protected override void Fit(double width, double height)
    {
        // Five things on a wire need a wide tile; in a narrow one the same checks are a list.
        if (_whole != null)
        {
            var chain = width >= 620 && height >= 170;
            if (chain != ReferenceEquals(Child, _whole))
            {
                (_list.Content, _button!.Content) = (null, null);
                (chain ? _button : _list).Content = _push.View;
                Child = chain ? _whole : _usual;
            }
        }
        foreach (var row in _rows)
        {
            row.Row.MinHeight = Math.Clamp(height * 0.115, 34, 58);
        }
    }

    private async void Run()
    {
        if (_running)
        {
            return;
        }
        if (_failed != null)
        {
            // The checks named the trouble: the button does what helps, and the next press checks again.
            var helps = Board.Instead is { } instead && instead != V2pnTabDo.Check ? instead
                : Board.Now.State.Problem ? V2pnTabDo.AppFix
                : Board.Now.State.HasSupport ? V2pnTabDo.Support : (V2pnTabDo?)null;
            (_failed, _passed) = (null, -1);
            Show();
            if (helps is { } what)
            {
                if (what == V2pnTabDo.Support)
                {
                    Board.Chat(() => Board.Actions.Do(what));
                }
                else
                {
                    Board.Actions.Do(what);
                }
                return;
            }
        }
        (_running, _passed, _failed) = (true, 0, null);
        Show();
        var check = _check;
        try
        {
            var walk = Task.CompletedTask;
            var failed = await Board.Actions.DiagnoseAsync(i => walk = PassAsync(check, walk, i + 1));
            await walk;
            check.Failed = failed;
        }
        catch (Exception ex)
        {
            Logging.SaveLog("V2pn tab diagnosis", ex);
            check.Passed = -1;
        }
        finally
        {
            check.Running = false;
            check.Tile.Show();
        }
    }

    /// <summary>The answers may come all at once; the chain shows them one after another, at the pace of its current.</summary>
    private static async Task PassAsync(Check check, Task before, int passed)
    {
        await before;
        check.Passed = passed;
        check.Tile.Show();
        if (check.Tile._chain is { IsEffectivelyVisible: true } && Common.Motion.Enabled)
        {
            await Task.Delay(TimeSpan.FromSeconds(TabChain.Reaches));
        }
    }

    private void Show()
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            var (_, mark, ok, no, text) = _rows[i];
            var failed = _failed == i;
            var passed = !failed && i < _passed;
            var now = _running && i == _passed;
            (ok.IsVisible, no.IsVisible) = (passed, failed);
            mark.Background = passed ? TabPaint.B(Fill.Accent) : failed ? TabPaint.B(V2pnColor.Parse("#FF8C8C")) : null;
            mark.BoxShadow = passed || failed ? default : BoxShadows.Parse($"inset 0 0 0 2 {(now ? Fill.Ink : Fill.Line).Hex}");
            text.Foreground = TabPaint.B(passed || failed || now ? Fill.Ink : Fill.Muted);
            text.FontWeight = failed ? FontWeight.SemiBold : FontWeight.Normal;
        }
        _push.Label = _running ? L.TabDiagRunning
            : _failed != null ? Board.Instead is { } what && what != V2pnTabDo.Check ? TabSay.MainLabel(what, Board.Now, Board.Tab.Words)
                : Board.Now.State.Problem ? Board.Now.ProblemFix ?? L.TabCheckAgain
                : Board.Now.State.HasSupport ? L.TabWrite : L.TabCheckAgain
            : _passed >= _rows.Count ? L.TabDiagFine : L.TabCheck;
        if (_chain == null)
        {
            return;
        }
        _chain.Show(_passed, _failed, _running);
        var stations = L.TabChain;
        Cipher(_verdict!, _failed is { } broken ? stations[broken].Trouble : _running ? null : _passed >= stations.Length ? L.TabChainFine : L.TabChainHint);
        foreach (var ((name, says), i) in _steps.Select((s, i) => (s, i)))
        {
            var behind = _failed is { } at && i > at;
            name.Foreground = TabPaint.B(behind ? Fill.Muted : Fill.Ink);
            Cipher(says, _failed == i ? stations[i].Wrong : behind ? L.TabChainLeft : i < _passed ? stations[i].Fine : _running && i == _passed ? L.TabChainNow : " ", $"says {i}");
        }
    }

    public override object? Kept
    {
        get => _check;
        set
        {
            if (value is Check check)
            {
                (_check, check.Tile) = (check, this);
                Show();
            }
        }
    }
}

/// <summary>How to reach the provider: its chat and its mail.</summary>
internal sealed class TabHelpBlock : TabBlock
{
    public TabHelpBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _note = Say(spec.Note, muted: true);
        _body = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        Child = Column(Top(spec.Title, _note), null, _body);
    }

    private readonly TextBlock _note;
    private readonly ContentControl _body;
    private bool? _chat;

    public override void Update(TabSnapshot s)
    {
        if (_chat == s.State.HasSupport)
        {
            return;
        }
        _chat = s.State.HasSupport;
        var mail = Board.Tab.Links.Mail;
        var ways = new List<Control>();
        if (s.State.HasSupport)
        {
            ways.Add(Way("chat", L.TabChat, L.TabChatText, () => Board.Chat(() => Board.Actions.Do(V2pnTabDo.Support))));
        }
        if (mail != null)
        {
            ways.Add(Way("mail", L.TabMail, mail, () => Board.Actions.Mail(mail)));
        }
        _note.IsVisible = ways.Count > 0;
        if (ways.Count == 0)
        {
            var none = Say(L.TabHelpNone, muted: true, wrap: true);
            none.VerticalAlignment = VerticalAlignment.Top;
            _body.Content = none;
            return;
        }
        var row = new Grid { ColumnDefinitions = new(ways.Count == 1 ? "*" : "*,*"), ColumnSpacing = 8 };
        foreach (var (way, i) in ways.Select((w, i) => (w, i)))
        {
            Grid.SetColumn(way, i);
            row.Children.Add(way);
        }
        _body.Content = row;
    }

    private Button Way(string icon, string name, string about, Action run)
    {
        var about1 = Say(about, muted: true, wrap: true);
        var text = new StackPanel { Children = { Say(name, 16, FontWeight.SemiBold), about1 } };
        DockPanel.SetDock(text, Dock.Bottom);
        var ground = new Border
        {
            Background = TabPaint.B(Fill.Soft),
            CornerRadius = Corner(20),
            Padding = new Thickness(16),
            Child = new DockPanel { Children = { text, new TabIcon(icon, 26, Fill.Ink) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top } } },
        };
        var press = Press(ground, run, name, ground.CornerRadius.TopLeft);
        press.VerticalAlignment = VerticalAlignment.Stretch;
        return press;
    }
}

/// <summary>Questions and answers; one answer is open at a time.</summary>
internal sealed class TabFaqBlock : TabBlock
{
    private readonly List<(TextBlock Answer, TabIcon Arrow)> _rows = [];
    private int _open = -1;

    public TabFaqBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        var list = new StackPanel();
        foreach (var (item, i) in spec.Items.Select((r, i) => (r, i)))
        {
            var answer = Say(item.ElementAtOrDefault(1), muted: true, wrap: true);
            answer.IsVisible = false;
            answer.Margin = new Thickness(0, 0, 30, 14);
            var arrow = new TabIcon("down", 16, Fill.Muted) { RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("rotate(0deg)") };
            if (Common.Motion.Enabled)
            {
                arrow.Transitions = [new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(200) }];
            }
            Grid.SetColumn(arrow, 1);
            var question = new Border
            {
                MinHeight = 44,
                Background = Brushes.Transparent,
                Child = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12, Children = { Say(item[0], weight: FontWeight.Medium, wrap: true), arrow } },
            };
            _rows.Add((answer, arrow));
            if (i > 0)
            {
                list.Children.Add(Line());
            }
            list.Children.Add(Press(question, () => Open(i), item[0], 6));
            list.Children.Add(answer);
        }
        Child = Column(Top(spec.Title), null, TabParts.Scroll(list));
    }

    public override object? Kept
    {
        get => _open;
        set
        {
            if (value is >= 0)
            {
                Open((int)value);
            }
        }
    }

    private void Open(int i)
    {
        _open = _open == i ? -1 : i;
        for (var k = 0; k < _rows.Count; k++)
        {
            var (answer, arrow) = _rows[k];
            var on = k == _open;
            if (on && !answer.IsVisible)
            {
                _ = Common.Motion.Enter(answer, dy: -4, ms: 180);
            }
            answer.IsVisible = on;
            arrow.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse(on ? "rotate(180deg)" : "rotate(0deg)");
        }
    }
}

/// <summary>Four of V2pn's own settings, the ones people ask their provider about.</summary>
internal sealed class TabOptionsBlock : TabBlock
{
    private readonly List<(TabOption Option, TabToggle Toggle, Border Row, Button Press)> _rows = [];
    private IReadOnlySet<TabOption> _on = new HashSet<TabOption>();

    public TabOptionsBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        var list = new StackPanel();
        foreach (var (option, name) in new[]
                 {
                     (TabOption.Vpn, L.TabOptVpn), (TabOption.RussiaDirect, L.TabOptRussia),
                     (TabOption.ChangeFailed, L.TabOptSwitch), (TabOption.StartWithSystem, L.TabOptStart),
                 })
        {
            var toggle = new TabToggle(Fill);
            Grid.SetColumn(toggle, 1);
            var row = new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = TabPaint.B(Fill.Line),
                BorderThickness = new Thickness(0, _rows.Count == 0 ? 0 : 1, 0, 0),
                Child = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12, Children = { Say(name, wrap: true), toggle } },
            };
            var press = Press(row, () => Board.Actions.Set(option, !_on.Contains(option)), name, 6);
            _rows.Add((option, toggle, row, press));
            list.Children.Add(press);
        }
        Child = Column(Top(spec.Title), null, TabParts.Scroll(list));
    }

    protected override void Fit(double width, double height)
    {
        foreach (var row in _rows)
        {
            row.Row.MinHeight = Math.Clamp(height * 0.18, 42, 58);
        }
    }

    public override void Update(TabSnapshot s)
    {
        _on = s.On;
        foreach (var (option, toggle, _, press) in _rows)
        {
            toggle.On = s.On.Contains(option);
            Avalonia.Automation.AutomationProperties.SetItemStatus(press, toggle.On ? "1" : "0");
        }
    }
}

/// <summary>A switch in the provider's colours.</summary>
internal sealed class TabToggle : Border
{
    private readonly Border _knob;
    private readonly TabFill _fill;
    private bool? _on;

    public TabToggle(TabFill fill)
    {
        _fill = fill;
        (Width, Height, CornerRadius, VerticalAlignment) = (42, 24, new CornerRadius(12), VerticalAlignment.Center);
        _knob = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Margin = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Left };
        if (Common.Motion.Enabled)
        {
            _knob.Transitions = [new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(180), Easing = Common.Motion.Out }];
        }
        Child = _knob;
        On = false;
    }

    public bool On
    {
        get => _on == true;
        set
        {
            if (_on == value)
            {
                return;
            }
            _on = value;
            Background = TabPaint.B(value ? _fill.Accent : TabPaint.Mix(_fill.Ground, _fill.Ink, 0.3));
            _knob.Background = TabPaint.B(value ? _fill.OnAccent : _fill.Ground);
            _knob.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse(value ? "translateX(18px)" : "translateX(0px)");
        }
    }
}

/// <summary>A heading and a few words of the provider's.</summary>
internal sealed class TabTextBlock : TabBlock
{
    private readonly TextBlock _title;

    public TabTextBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _title = Head(spec.Title, 24, wrap: true);
        Child = TabParts.Scroll(new StackPanel { Margin = Around, Spacing = 6, Children = { _title, Say(spec.Body, muted: true, wrap: true) } });
    }

    protected override void Fit(double width, double height) => _title.FontSize = Math.Clamp(height * 0.22, 20, 34);
}

/// <summary>One large button with the provider's words. What it does is one of five things V2pn knows.</summary>
internal sealed class TabTapBlock : TabBlock
{
    private readonly TextBlock _text;
    private readonly Button _press;

    public TabTapBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _text = Head(spec.Title ?? L.TabOpenSite, 22, wrap: true);
        _text.VerticalAlignment = VerticalAlignment.Bottom;
        var arrow = new TabIcon("right", 28, Fill.Ink) { VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetColumn(arrow, 1);
        _press = Press(new Border { Background = Brushes.Transparent, Padding = Around, Child = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 14, Children = { _text, arrow } } },
            Run, _text.Text, Paint.Radius);
        _press.VerticalAlignment = VerticalAlignment.Stretch;
        Child = _press;
    }

    private void Run()
    {
        switch (Spec.Tap)
        {
            case V2pnTabTaps.Toggle:
                Board.Toggle();
                break;
            case V2pnTabTaps.Best when Board.Instead is { } instead:
                Board.Actions.Do(instead);
                break;
            case V2pnTabTaps.Best:
                Board.Actions.ConnectBest();
                break;
            case V2pnTabTaps.Pay:
                Board.Pay();
                break;
            case V2pnTabTaps.Support when Board.Instead != null || Board.Now.State.Problem:
                Board.Chat(() => Board.Actions.Do(V2pnTabDo.Support));
                break;
            case V2pnTabTaps.Support:
                Board.Chat(Board.Actions.OpenChat);
                break;
            default:
                Board.Actions.Do(V2pnTabDo.Cabinet);
                break;
        }
    }

    protected override void Fit(double width, double height) => _text.FontSize = Math.Clamp(Math.Min(width * 0.07, height * 0.3), 18, 28);

    public override void Update(TabSnapshot s)
    {
        // A button that would lead nowhere is not pressed: the provider gave no such address.
        var leads = Spec.Tap switch
        {
            V2pnTabTaps.Cabinet => s.State.HasCabinet,
            V2pnTabTaps.Pay => V2pnTabRules.Renew(s.State) != null,
            V2pnTabTaps.Support => s.State.HasSupport,
            _ => true,
        };
        _press.IsEnabled = leads;
        _press.Opacity = leads ? 1 : 0.5;
    }
}

/// <summary>A picture of the pack.</summary>
internal sealed class TabPictureBlock : TabBlock
{
    public TabPictureBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        if (Scene.Picture(board.Partner, spec.Src) is { } picture)
        {
            Child = new Image { Source = picture, Stretch = Stretch.UniformToFill };
        }
    }
}
