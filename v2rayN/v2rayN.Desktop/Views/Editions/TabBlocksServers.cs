using Avalonia.Layout;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>
/// The provider's servers: a table, cards or a plain list, with a search and the filters that make sense for them; "race" is
/// the plain list with a button that tests them side by side and shows it.
/// A row stays the same control while its numbers change, so a ping test moves nothing under the pointer.
/// </summary>
internal sealed class TabServersBlock : TabBlock
{
    /// <summary>More than this are shown when asked for: a provider may send hundreds.</summary>
    private const int First = 60;

    private const string All = "all";
    private const string Fav = "fav";

    private readonly string _look;
    private readonly TextBox? _search;
    private readonly StackPanel _chips = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly Panel _rows;
    private readonly TextBlock _none;
    private readonly Button _more;
    private readonly TextBlock _moreText;
    private readonly Grid? _head;
    private readonly Dictionary<string, Row> _made = new(StringComparer.Ordinal);
    private IReadOnlyList<TabServer>? _servers;
    private string _filter = All;
    private string _filterKeys = string.Empty;
    private bool _all;
    private bool _dim;
    private bool _narrow;
    private bool _loads;
    private bool _uses;

    public TabServersBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _look = spec.Look ?? "table";
        _rows = _look == "cards" ? new TabWrap { Gap = Paint.Gap, Least = 150 } : new StackPanel();
        _none = Say(L.TabNothingFound, muted: true, wrap: true);
        _none.Margin = new Thickness(0, 18);
        _moreText = Say(null, weight: FontWeight.Medium);
        _moreText.HorizontalAlignment = HorizontalAlignment.Center;
        _more = Press(new Border { Height = 40, Child = _moreText }, () =>
        {
            _all = true;
            Refill();
        }, null, 10);

        var top = new StackPanel();
        if (Top(spec.Title) is { } title)
        {
            top.Children.Add(title);
        }
        if (_look == "race")
        {
            var find = Push(L.TabRaceStart, () => Board.StartRace(ShowRace), 46, 15);
            find.View.Margin = new Thickness(0, 0, 0, 8);
            top.Children.Add(find.View);
            _find = find.View;
        }
        if (_look is not ("list" or "race"))
        {
            _search = Search();
            var field = new Border
            {
                Height = 34,
                MaxWidth = 260,
                Padding = new Thickness(12, 0),
                CornerRadius = Corner(17),
                Background = TabPaint.B(Fill.Soft),
                Child = new DockPanel { Children = { new TabIcon("search", 16, Fill.Muted) { Margin = new Thickness(0, 0, 8, 0) }, _search } },
            };
            field.HorizontalAlignment = HorizontalAlignment.Left;
            _search.GotFocus += (_, _) => field.BoxShadow = BoxShadows.Parse($"0 0 0 2 {Fill.Accent.Hex}");
            _search.LostFocus += (_, _) => field.BoxShadow = default;
            var bar = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 6, RowSpacing = 8, Margin = new Thickness(0, 0, 0, 12), Children = { field, _chips } };
            Grid.SetColumn(_chips, 1);
            field.HorizontalAlignment = HorizontalAlignment.Stretch;
            _chips.HorizontalAlignment = HorizontalAlignment.Left;
            bar.ColumnDefinitions = new("260,*");
            _bar = bar;
            top.Children.Add(bar);
        }
        if (_look == "table")
        {
            _head = new Grid { Height = 32 };
            top.Children.Add(_head);
        }
        var list = new StackPanel { Children = { _rows, _none, _more } };
        var scroll = TabParts.Scroll(list);
        // The rows' own rounded ends reach past the words, as their letters line up with the title.
        if (_look != "cards")
        {
            scroll.Margin = new Thickness(-Reach, 0);
            _none.Margin = new Thickness(Reach, _none.Margin.Top, Reach, _none.Margin.Bottom);
            ClipToBounds = !Fill.Bare;
        }
        _usual = Column(top, null, scroll);
        Child = _usual;
    }

    private readonly Control _usual;
    private readonly Control? _find;

    // ---- the race ----

    private readonly Dictionary<string, (Control Row, TabLane Lane, TextBlock Name, TextBlock Says, Border Ground)> _lanes = new(StringComparer.Ordinal);
    private TabRace? _race;
    private StackPanel? _track;

    /// <summary>The rows become lanes while the servers race, and rows again after it.</summary>
    private void ShowRace()
    {
        if (Board.Race is not { } race)
        {
            _race = null;
            Child = _usual;
            return;
        }
        if (_race != race)
        {
            _race = race;
            _lanes.Clear();
            _track = new StackPanel();
            foreach (var server in race.Lanes)
            {
                var (name, says, lane) = (Say(server.City, weight: FontWeight.Medium), Say(null, muted: true), new TabLane(Fill, race, server.IndexId));
                says.FontFeatures = TabParts.Tabular;
                says.HorizontalAlignment = HorizontalAlignment.Right;
                var flag = TabParts.Flag(server.Code);
                var row = new Grid { ColumnDefinitions = new("24,*,*"), ColumnSpacing = 12, Children = { flag, name, lane, says } };
                foreach (var (cell, column) in new (Control, int)[] { (name, 1), (lane, 2), (says, 2) })
                {
                    Grid.SetColumn(cell, column);
                }
                var ground = new Border { Height = 44, Padding = new Thickness(Reach, 0), CornerRadius = Corner(10), Child = row };
                _lanes[server.IndexId] = (ground, lane, name, says, ground);
            }
            var lanes = TabParts.Scroll(_track);
            lanes.Margin = new Thickness(-Reach, 0);
            Child = Column(Top(L.TabRaceTitle), null, lanes);
        }
        foreach (var (id, (_, lane, name, says, ground)) in _lanes)
        {
            var (answer, won) = (race.Answer(id), race.First == id);
            var fill = won ? Lit : Fill;
            Set(says, answer == 0 ? null : TabSay.Ping(answer));
            lane.IsVisible = answer == 0;
            (name.Foreground, says.Foreground) = (TabPaint.B(fill.Ink), TabPaint.B(answer > 0 ? fill.Ink : fill.Muted));
            ground.Background = won ? TabPaint.B(fill.Ground) : Brushes.Transparent;
        }
        // Who has answered goes up, in the order of the answers.
        var order = race.Lanes.OrderBy(v => race.Answer(v.IndexId) switch { > 0 and var ms => ms, 0 => 1_000_000, _ => 2_000_000 }).Select(v => _lanes[v.IndexId].Row).ToList();
        if (!order.SequenceEqual(_track!.Children))
        {
            _track.Children.Clear();
            _track.Children.AddRange(order);
        }
    }

    public override object? Kept
    {
        get => (_filter, _search?.Text, _all);
        set
        {
            if (value is (string filter, var text, bool all))
            {
                (_filter, _all) = (filter, all);
                if (_search != null && text is string find)
                {
                    _search.Text = find;
                }
                PaintChips();
                Refill();
            }
        }
    }

    /// <summary>How far the ground of a row goes past its words: on a tile into its own margin, without one into the gap between the tiles.</summary>
    private double Reach => Fill.Bare ? Math.Min(12, Math.Floor(Paint.Gap * 0.6)) : 12;

    private readonly Grid? _bar;

    private TextBox Search()
    {
        var box = new TextBox
        {
            PlaceholderText = L.TabFindServer,
            FontFamily = Paint.Text,
            FontSize = 14,
            Padding = default,
            MinHeight = 0,
            MinWidth = 0,
            BorderThickness = default,
            Background = Brushes.Transparent,
            Foreground = TabPaint.B(Fill.Ink),
            CaretBrush = TabPaint.B(Fill.Ink),
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        TabParts.Plain(box, Fill);
        Avalonia.Automation.AutomationProperties.SetName(box, L.TabFindServer);
        box.TextChanged += (_, _) => Refill();
        return box;
    }

    protected override void Fit(double width, double height)
    {
        if (_bar != null)
        {
            // Where both do not fit side by side, the filters go under the search.
            var under = width < 420;
            _bar.ColumnDefinitions = new(under ? "*" : width < 560 ? "170,*" : "260,*");
            _bar.RowDefinitions = new(under ? "Auto,Auto" : "Auto");
            Grid.SetColumn(_chips, under ? 0 : 1);
            Grid.SetRow(_chips, under ? 1 : 0);
            ((Control)_bar.Children[0]).MaxWidth = under ? double.PositiveInfinity : 260;
        }
        if (_narrow != width < 560)
        {
            _narrow = width < 560;
            Columns();
            Refill();
        }
    }

    public override void Update(TabSnapshot s)
    {
        if (_look == "race" && (Board.Race != null || _race != null))
        {
            ShowRace();
        }
        var dim = Board.Instead != null;
        if (_find != null)
        {
            (_find.IsEnabled, _find.Opacity) = (!dim, dim ? 0.5 : 1);
        }
        if (_servers != null && _dim == dim && _servers.SequenceEqual(s.Servers, SameServer.Instance))
        {
            return;
        }
        var loads = s.Servers.Any(v => v.Load != null);
        var uses = s.Servers.Any(v => v.Purposes.Count > 0);
        var columns = _servers == null || loads != _loads || uses != _uses;
        (_servers, _dim, _loads, _uses) = (s.Servers, dim, loads, uses);
        if (columns)
        {
            Columns();
        }
        Chips();
        Refill();
    }

    private sealed class SameServer : IEqualityComparer<TabServer>
    {
        public static readonly SameServer Instance = new();

        public bool Equals(TabServer? a, TabServer? b) => ReferenceEquals(a, b)
            || (a != null && b != null && a with { Purposes = [] } == (b with { Purposes = [] }) && a.Purposes.SequenceEqual(b.Purposes));

        public int GetHashCode(TabServer v) => v.IndexId.GetHashCode(StringComparison.Ordinal);
    }

    /// <summary>All, the favourites, and the first two purposes the provider named.</summary>
    private void Chips()
    {
        if (_look is "list" or "race")
        {
            return;
        }
        var uses = V2pnPurposes.All.Where(p => _servers!.Any(v => v.Purposes.Contains(p))).Take(_narrow ? 0 : 2).ToList();
        var keys = string.Join(',', uses) + _narrow;
        if (keys == _filterKeys)
        {
            return;
        }
        _filterKeys = keys;
        if (_filter is not (All or Fav) && !uses.Contains(_filter))
        {
            _filter = All;
        }
        _chips.Children.Clear();
        foreach (var (key, name) in new[] { (All, L.TabAll), (Fav, L.TabFavorites) }.Concat(uses.Select(u => (u, V2pnPurposes.Label(u)))))
        {
            var text = Say(name, weight: FontWeight.Medium);
            var ground = new Border { Height = 34, Padding = new Thickness(14, 0), CornerRadius = Corner(17), Child = text, Tag = key };
            var chip = Press(ground, () =>
            {
                _filter = key;
                PaintChips();
                Refill();
            }, name, ground.CornerRadius.TopLeft);
            chip.HorizontalAlignment = HorizontalAlignment.Left;
            _chips.Children.Add(chip);
            _chipList.Add((key, ground, text));
        }
        _chipList.RemoveAll(c => !_chips.Children.Any(b => ReferenceEquals(((Border)((Button)b).Content!).Child, c.Ground)));
        PaintChips();
    }

    private readonly List<(string Key, Border Ground, TextBlock Text)> _chipList = [];

    private void PaintChips()
    {
        foreach (var (key, ground, text) in _chipList)
        {
            ground.Background = TabPaint.B(key == _filter ? Fill.Ink : Fill.Soft);
            text.Foreground = TabPaint.B(key == _filter ? Fill.Ground : Fill.Muted);
        }
    }

    // The table's columns: the provider's load and purposes only when it named them and there is room.
    private void Columns()
    {
        RenewChips();
        foreach (var row in _made.Values)
        {
            row.Columns(Widths(), _loads && !_narrow, _uses && !_narrow, _narrow);
        }
        if (_head == null)
        {
            return;
        }
        _head.ColumnDefinitions = new(Widths());
        _head.Children.Clear();
        var names = new (string Name, int Column, bool Shown)[] { (L.TabServer, 0, true), (L.TabPing, 1, true), (L.TabLoad, 2, _loads && !_narrow), (L.TabGoodFor, 3, _uses && !_narrow) };
        foreach (var (name, column, _) in names.Where(n => n.Shown))
        {
            var text = Say(name, 13, muted: true);
            Grid.SetColumn(text, column);
            _head.Children.Add(text);
        }
    }

    private void RenewChips()
    {
        _filterKeys = string.Empty;
        if (_servers != null)
        {
            Chips();
        }
    }

    private string Widths() => _narrow ? "1.6*,*,0,0,32" : $"2.4*,*,{(_loads ? "1.2*" : "0")},{(_uses ? "1.5*" : "0")},32";

    private void Refill()
    {
        if (_servers == null)
        {
            return;
        }
        var find = _search?.Text?.Trim() ?? string.Empty;
        var found = _servers.Where(v => _filter switch { All => true, Fav => v.Favorite, _ => v.Purposes.Contains(_filter) })
            .Where(v => find.Length == 0 || v.City.Contains(find, StringComparison.CurrentCultureIgnoreCase) || (v.Country?.Contains(find, StringComparison.CurrentCultureIgnoreCase) ?? false)).ToList();
        var shown = _all ? found : found.Take(First).ToList();
        _more.IsVisible = shown.Count < found.Count;
        Set(_moreText, string.Format(L.TabShowAll, found.Count));
        Avalonia.Automation.AutomationProperties.SetName(_more, _moreText.Text);
        _none.IsVisible = found.Count == 0;
        Set(_none, _servers.Count == 0 ? L.TabBigPaused : _filter == Fav && find.Length == 0 ? L.TabNoFavorites : L.TabNothingFound);

        foreach (var gone in _made.Keys.Except(_servers.Select(v => v.Key)).ToList())
        {
            _made.Remove(gone);
        }
        var rows = new List<Control>();
        foreach (var (server, i) in shown.Select((v, i) => (v, i)))
        {
            if (!_made.TryGetValue(server.Key, out var row))
            {
                _made[server.Key] = row = _look switch { "cards" => new Card(this), "list" or "race" => new Plain(this), _ => new TableRow(this) };
                row.Columns(Widths(), _loads && !_narrow, _uses && !_narrow, _narrow);
            }
            row.Id = server.IndexId;
            row.Show(server, _dim, i > 0 && !shown[i - 1].Selected && !server.Selected);
            rows.Add(row.View);
        }
        if (!rows.SequenceEqual(_rows.Children))
        {
            _rows.Children.Clear();
            _rows.Children.AddRange(rows);
        }
    }

    private abstract class Row
    {
        public Control View { get; protected init; } = null!;

        /// <summary>The server a press connects to: a pool's row stands for another one as the pings come in.</summary>
        public string Id { get; set; } = string.Empty;

        public abstract void Show(TabServer v, bool dim, bool line);

        public virtual void Columns(string widths, bool load, bool use, bool narrow)
        {
        }
    }

    /// <summary>What stands after the name: the country, and for a pool how many of its servers answer.</summary>
    private static string? About(TabServer v)
    {
        var country = v.Country == v.City ? null : v.Country;
        if (v.Pool is not { } pool)
        {
            return country;
        }
        var count = pool.Measured ? string.Format(L.SeriesOnline, pool.Online, pool.Count) : L.TabPool(pool.Count);
        return country.IsNullOrEmpty() ? count : $"{country}, {count}";
    }

    /// <summary>How near the server is, in three bars.</summary>
    private sealed class Signal : Control
    {
        private int _bars;
        private IBrush _on = Brushes.Black;
        private IBrush _off = Brushes.Black;

        public Signal()
        {
            Width = 13;
            Height = 12;
            Margin = new Thickness(0, 0, 8, 0);
            VerticalAlignment = VerticalAlignment.Center;
        }

        public void Show(int delay, TabFill f)
        {
            _bars = delay <= 0 ? 0 : delay < 100 ? 3 : delay < 250 ? 2 : 1;
            (_on, _off) = (TabPaint.B(f.Ink), TabPaint.B(TabPaint.Mix(f.Ground, f.Ink, 0.22)));
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            foreach (var (h, i) in new[] { 5, 8, 12 }.Select((h, i) => (h, i)))
            {
                context.DrawRectangle(i < _bars ? _on : _off, null, new RoundedRect(new Rect(i * 5, 12 - h, 3, h), 1));
            }
        }
    }

    private TabFill Lit => _lit ??= new TabFill(Fill.Accent, Fill.OnAccent, Fill.OnAccent, Fill.Accent, Fill.OnAccent);

    private TabFill? _lit;

    private sealed class TableRow : Row
    {
        private readonly TabServersBlock _of;
        private readonly Border _ground;
        private readonly Border _line;
        private readonly Grid _grid;
        private readonly ContentControl _flag = new();
        private readonly TextBlock _city;
        private readonly TextBlock _country;
        private readonly Signal _signal = new();
        private readonly TextBlock _ping;
        private readonly StackPanel _loadCell;
        private readonly TabLoad _load;
        private readonly TextBlock _loadText;
        private readonly TextBlock _use;
        private readonly TabIcon _starOff;
        private readonly TabIcon _starOn;
        private readonly Button _star;
        private TabServer? _shown;
        private TabFill? _fill;
        private bool _narrow;

        public TableRow(TabServersBlock of)
        {
            _of = of;
            _city = of.Say(null, weight: FontWeight.SemiBold);
            _country = of.Say(null, muted: true);
            _ping = of.Say(null);
            _ping.FontFeatures = TabParts.Tabular;
            _load = new TabLoad { Width = 64, Height = 5 };
            _loadText = of.Say(null);
            _loadText.FontFeatures = TabParts.Tabular;
            _use = of.Say(null, muted: true);
            var place = new DockPanel { Children = { _flag, _city, _country } };
            _flag.Margin = new Thickness(0, 0, 12, 0);
            _city.Margin = new Thickness(0, 0, 12, 0);
            var ping = new StackPanel { Orientation = Orientation.Horizontal, Children = { _signal, _ping } };
            _loadCell = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { _load, _loadText } };
            foreach (var (cell, column) in new (Control, int)[] { (ping, 1), (_loadCell, 2), (_use, 3) })
            {
                Grid.SetColumn(cell, column);
            }
            _grid = new Grid { Margin = new Thickness(of.Reach, 0), IsHitTestVisible = false, Children = { place, ping, _loadCell, _use } };
            _ground = new Border { Height = 47, CornerRadius = of.Corner(10), Child = _grid };
            var press = of.Press(_ground, () => of.Board.Choose(Id), null, 10);
            _starOff = new TabIcon("star", 17, TabPaint.Mix(of.Fill.Ground, of.Fill.Ink, 0.4));
            _starOn = new TabIcon("star", 17, of.Fill.Ink) { Filled = true };
            foreach (var icon in new[] { _starOff, _starOn })
            {
                icon.HorizontalAlignment = HorizontalAlignment.Center;
            }
            _star = of.Press(new Border { Background = Brushes.Transparent, Child = new Panel { Children = { _starOff, _starOn } } },
                () => of.Board.Actions.Favorite(Id, _shown?.Favorite != true), L.TabFavorites, 16);
            _star.Width = _star.Height = 32;
            _star.HorizontalAlignment = HorizontalAlignment.Right;
            _star.Margin = new Thickness(0, 0, of.Reach, 0);
            _line = of.Line();
            _line.VerticalAlignment = VerticalAlignment.Top;
            _line.Margin = new Thickness(of.Reach, 0);
            _line.IsHitTestVisible = false;
            Choose = press;
            View = new Panel { Children = { press, _line, _star } };
        }

        private Button Choose { get; }

        public override void Columns(string widths, bool load, bool use, bool narrow)
        {
            _grid.ColumnDefinitions = new(widths);
            (_loadCell.IsVisible, _use.IsVisible, _country.IsVisible) = (load, use, !narrow);
            if (_narrow != narrow)
            {
                // The words for "no ping" are long: written again by the next Show.
                (_narrow, _shown) = (narrow, null);
            }
        }

        /// <summary>"Игры" inside a line is "игры"; "YouTube" stays.</summary>
        private static string Low(string name) => name.Skip(1).Any(char.IsUpper) ? name : name.ToLower(CultureInfo.CurrentUICulture);

        public override void Show(TabServer v, bool dim, bool line)
        {
            _line.IsVisible = line;
            View.Opacity = dim ? 0.5 : 1;
            var fill = v.Selected && !dim ? _of.Lit : _of.Fill;
            if (_shown == v && _fill == fill)
            {
                return;
            }
            if (_shown?.Code != v.Code)
            {
                _flag.Content = TabParts.Flag(v.Code);
            }
            (_shown, _fill) = (v, fill);
            _ground.Background = ReferenceEquals(fill, _of.Fill) ? Brushes.Transparent : TabPaint.B(fill.Ground);
            Set(_city, v.City);
            Set(_country, About(v));
            Set(_ping, _narrow && v.Delay <= 0 ? "—" : TabSay.Ping(v.Delay));
            _signal.Show(v.Delay, fill);
            _load.Show(v.Load, fill);
            Set(_loadText, v.Load is { } load ? $"{load} %" : null);
            Set(_use, string.Join(", ", v.Purposes.Select(p => Low(V2pnPurposes.Label(p)))));
            var (ink, muted) = (TabPaint.B(fill.Ink), TabPaint.B(fill.Muted));
            (_city.Foreground, _ping.Foreground, _loadText.Foreground, _country.Foreground, _use.Foreground) = (ink, ink, ink, muted, muted);
            (_starOn.IsVisible, _starOff.IsVisible) = (v.Favorite, !v.Favorite);
            // A star is one server's; a pool's row stands for another one tomorrow.
            _star.IsVisible = v.Pool == null;
            // On the accent the star's own ink may not read: it stands on a small patch of the tile.
            ((Border)((Border)_star.Content!).Child!).Background = ReferenceEquals(fill, _of.Fill) ? Brushes.Transparent : TabPaint.B(_of.Fill.Ground);
            ((Border)((Border)_star.Content!).Child!).CornerRadius = new CornerRadius(16);
            Avalonia.Automation.AutomationProperties.SetName(Choose, $"{v.City}, {TabSay.Ping(v.Delay)}");
        }
    }

    private sealed class Card : Row
    {
        private readonly TabServersBlock _of;
        private readonly Border _ground;
        private readonly ContentControl _flag = new() { Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock _city;
        private readonly TextBlock _country;
        private readonly Signal _signal = new();
        private readonly TextBlock _ping;
        private readonly TabFill _own;

        public Card(TabServersBlock of)
        {
            _of = of;
            var f = of.Fill;
            // Straight on the background the cards are cards of the provider's; on a tile they are a step off it.
            _own = f.Bare ? of.Paint.Fill(V2pnTabTones.Card) : f with { Ground = f.Soft };
            _city = of.Say(null, 16, FontWeight.SemiBold);
            _country = of.Say(null, muted: true);
            _ping = of.Say(null);
            _ping.FontFeatures = TabParts.Tabular;
            _ground = new Border
            {
                Padding = new Thickness(16),
                CornerRadius = of.Corner(22),
                Child = new StackPanel
                {
                    Children = { _flag, _city, _country, new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0), Children = { _signal, _ping } } },
                },
            };
            View = of.Press(_ground, () => of.Board.Choose(Id), null, 22);
        }

        public override void Show(TabServer v, bool dim, bool line)
        {
            View.Opacity = dim ? 0.5 : 1;
            var f = v.Selected && !dim ? _of.Lit : _own;
            _ground.Background = TabPaint.B(f.Ground);
            _flag.Content = TabParts.Flag(v.Code, 34);
            Set(_city, v.City);
            Set(_country, About(v) ?? " ");
            Set(_ping, TabSay.Ping(v.Delay));
            _signal.Show(v.Delay, f);
            (_city.Foreground, _ping.Foreground, _country.Foreground) = (TabPaint.B(f.Ink), TabPaint.B(f.Ink), TabPaint.B(f.Muted));
            Avalonia.Automation.AutomationProperties.SetName(View, $"{v.City}, {TabSay.Ping(v.Delay)}");
        }
    }

    private sealed class Plain : Row
    {
        private readonly TabServersBlock _of;
        private readonly Border _ground;
        private readonly Border _line;
        private readonly ContentControl _flag = new() { Margin = new Thickness(0, 0, 12, 0) };
        private readonly TextBlock _city;
        private readonly TextBlock _ping;
        private readonly Button _press;

        public Plain(TabServersBlock of)
        {
            _of = of;
            _city = of.Say(null);
            _ping = of.Say(null, muted: true);
            _ping.FontFeatures = TabParts.Tabular;
            DockPanel.SetDock(_ping, Dock.Right);
            _ground = new Border { Height = 48, Padding = new Thickness(of.Reach, 0), CornerRadius = of.Corner(10), Child = new DockPanel { Children = { _flag, _ping, _city } } };
            _press = of.Press(_ground, () => of.Board.Choose(Id), null, 10);
            _line = of.Line();
            _line.VerticalAlignment = VerticalAlignment.Top;
            _line.Margin = new Thickness(of.Reach, 0);
            View = new Panel { Children = { _press, _line } };
        }

        public override void Show(TabServer v, bool dim, bool line)
        {
            _line.IsVisible = line;
            View.Opacity = dim ? 0.5 : 1;
            var f = v.Selected && !dim ? _of.Lit : _of.Fill;
            _ground.Background = ReferenceEquals(f, _of.Fill) ? Brushes.Transparent : TabPaint.B(f.Ground);
            _flag.Content = TabParts.Flag(v.Code);
            Set(_city, v.City);
            Set(_ping, TabSay.Ping(v.Delay));
            (_city.Foreground, _ping.Foreground) = (TabPaint.B(f.Ink), TabPaint.B(f.Muted));
            Avalonia.Automation.AutomationProperties.SetName(_press, $"{v.City}, {TabSay.Ping(v.Delay)}");
        }
    }
}

/// <summary>One lane of the race: an arrow that runs while the answer is awaited.</summary>
internal sealed class TabLane(TabFill fill, TabRace race, string id) : SignControl(fill)
{
    private const double High = 12;

    protected override int Pace => race.Answer(id) == 0 ? 60 : 0;

    protected override Size MeasureOverride(Size availableSize) => new(0, High);

    public override void Render(DrawingContext context)
    {
        Sheet.Size((int)(Bounds.Width / (High * TabSigns.Wide)), 1);
        var at = (int)(race.Ran(id) * (Sheet.Cols - 1));
        for (var x = 0; x <= at; x++)
        {
            Sheet.Put(x, 0, x == at ? '>' : '=', x > at - 4 ? SignSheet.Lamp : SignSheet.Quiet);
        }
        Sheet.Draw(context, new Point(0, (Bounds.Height - High) / 2), High, Tones);
    }
}

/// <summary>How busy a server is, by the provider's word.</summary>
internal sealed class TabLoad : Control
{
    private int? _load;
    private IBrush _on = Brushes.Black;
    private IBrush _off = Brushes.Black;

    public void Show(int? load, TabFill f)
    {
        (_load, _on, _off) = (load, TabPaint.B(f.Ink), TabPaint.B(TabPaint.Mix(f.Ground, f.Ink, 0.18)));
        VerticalAlignment = VerticalAlignment.Center;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (_load is not { } load)
        {
            return;
        }
        context.DrawRectangle(_off, null, new RoundedRect(new Rect(Bounds.Size), 2.5));
        if (load > 0)
        {
            context.DrawRectangle(_on, null, new RoundedRect(new Rect(0, 0, Math.Max(5, Bounds.Width * Math.Clamp(load, 0, 100) / 100), Bounds.Height), 2.5));
        }
    }
}

/// <summary>Equal cards, as many in a row as fit.</summary>
internal sealed class TabWrap : Panel
{
    public double Gap { get; init; }

    public double Least { get; init; }

    private int Count(double width) => Math.Max(1, (int)((width + Gap) / (Math.Max(Least, width * 0.2) + Gap)));

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 600 : availableSize.Width;
        var count = Count(width);
        var cell = (width - ((count - 1) * Gap)) / count;
        double height = 0;
        foreach (var child in Children)
        {
            child.Measure(new Size(cell, double.PositiveInfinity));
            height = Math.Max(height, child.DesiredSize.Height);
        }
        var rows = (Children.Count + count - 1) / count;
        return new Size(width, Math.Max(0, (rows * (height + Gap)) - Gap));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var count = Count(finalSize.Width);
        var cell = (finalSize.Width - ((count - 1) * Gap)) / count;
        var height = Children.Count == 0 ? 0 : Children.Max(c => c.DesiredSize.Height);
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].Arrange(new Rect(i % count * (cell + Gap), i / count * (height + Gap), cell, height));
        }
        return finalSize;
    }
}
