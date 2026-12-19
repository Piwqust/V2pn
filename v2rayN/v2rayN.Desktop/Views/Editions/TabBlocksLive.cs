using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Layout;
using Avalonia.Media.Transformation;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

// The blocks of a provider's tab that show the connection itself: the main button, the map, the way, the graphs, one number.

/// <summary>The main button with the state around it, in one of four looks.</summary>
internal sealed class TabConnectBlock : TabBlock
{
    private readonly TextBlock _big;
    private readonly TabPush _push;
    private readonly Button _at;
    private readonly DockPanel _atRow = new();
    private readonly TextBlock _time;
    private readonly Avalonia.Controls.Shapes.Ellipse _dot = new() { Width = 10, Height = 10, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _glow;
    private readonly TextBlock _sees;
    private readonly TextBlock _ping;
    private readonly TextBlock _speed;
    private StackPanel? _facts;
    private Border? _track;
    private Border? _knob;
    private TabRing? _ring;
    private TextBlock? _ringText;
    private Action<double, double>? _fit;
    private TabServer? _shown;
    private (TabPhase, bool, string?)? _state;

    public TabConnectBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _big = Head(board.Tab.Words.Off, 34, wrap: true);
        _big.HorizontalAlignment = HorizontalAlignment.Left;
        _push = Push(board.Tab.Words.Go, board.Toggle, 54, 16);
        _at = Press(_atRow, board.OpenServers, null, 6);
        _at.HorizontalAlignment = HorizontalAlignment.Left;
        _at.IsHitTestVisible = _at.Focusable = board.HasServers;
        _time = Say("0:00", muted: true);
        _time.FontFeatures = TabParts.Tabular;
        _glow = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Child = _dot, VerticalAlignment = VerticalAlignment.Center };
        (_sees, _ping, _speed) = (Fact(), Fact(), Fact());
        Child = spec.Look switch
        {
            "switch" => Switch(),
            "round" => Round(),
            "line" => OneLine(),
            _ => Tile(),
        };
    }

    private TextBlock Fact()
    {
        var text = Say("—", weight: FontWeight.Medium);
        text.FontFeatures = TabParts.Tabular;
        return text;
    }

    private DockPanel Tile()
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, Margin = new Thickness(-1, 0, 0, 10), Children = { _glow, _time } };
        _facts = new StackPanel { IsVisible = false };
        foreach (var (name, value) in new[] { (L.TabSitesSee, _sees), (L.TabPing, _ping), (L.TabSpeed, _speed) })
        {
            var label = Say(name, muted: true);
            Grid.SetColumn(value, 1);
            _facts.Children.Add(Line());
            _facts.Children.Add(new Grid { Height = 41, ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12, Children = { label, value } });
        }
        var top = new StackPanel { Children = { head, _big, _at } };
        _at.Margin = new Thickness(0, 12, 0, 0);
        _push.View.Margin = new Thickness(0, 12, 0, 0);
        var dock = new DockPanel { Margin = Around, LastChildFill = false, Children = { top, _push.View, _facts } };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(_push.View, Dock.Bottom);
        DockPanel.SetDock(_facts, Dock.Bottom);
        _fit = (w, h) =>
        {
            var low = h < 300;
            _push.Height = low ? 46 : 54;
            _at.Margin = new Thickness(0, low ? 8 : 12, 0, 0);
            head.Margin = new Thickness(-1, 0, 0, low ? 4 : 10);
            // Only where they stand clear of the words above, however many lines those take.
            using var words = new Avalonia.Media.TextFormatting.TextLayout(_big.Text ?? string.Empty, new Typeface(_big.FontFamily, FontStyle.Normal, _big.FontWeight), _big.FontSize, null,
                textWrapping: TextWrapping.Wrap, maxWidth: Math.Max(1, w - (2 * Pad)), lineHeight: _big.LineHeight);
            var above = 20 + head.Margin.Bottom + words.Height + _at.Margin.Top + 22;
            _facts.IsVisible = h - (2 * Pad) - _push.Height - 12 - (3 * 42) - 16 >= above;
        };
        return dock;
    }

    private Grid OneLine()
    {
        _push.Height = 44;
        _big.TextWrapping = TextWrapping.NoWrap;
        _big.TextTrimming = TextTrimming.CharacterEllipsis;
        _at.Margin = new Thickness(14, 0, 0, 0);
        var says = new DockPanel { Children = { _big, _at } };
        var row = new Grid { Margin = new Thickness(Pad, 0), ColumnDefinitions = new("Auto,*,Auto,Auto"), ColumnSpacing = 14 };
        foreach (var (control, column) in new (Control, int)[] { (_glow, 0), (says, 1), (_time, 2), (_push.View, 3) })
        {
            Grid.SetColumn(control, column);
            row.Children.Add(control);
        }
        foreach (var control in new Control[] { _big, _at, _push.View })
        {
            control.VerticalAlignment = VerticalAlignment.Center;
        }
        _fit = (w, _) =>
        {
            _at.IsVisible = w >= 560;
            _time.IsVisible = w >= 430;
        };
        return row;
    }

    private Grid Switch()
    {
        _knob = new Border { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(6), Background = TabPaint.B(Fill.Ground), Child = new TabIcon("power", 26, Fill.Ink) { HorizontalAlignment = HorizontalAlignment.Center } };
        _track = new Border { Child = _knob };
        if (Common.Motion.Enabled)
        {
            _knob.Transitions = [new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(320), Easing = Common.Motion.Out }];
            _track.Transitions = [new BrushTransition { Property = BackgroundProperty, Duration = TimeSpan.FromMilliseconds(250) }];
        }
        var press = Press(_track, Board.Toggle, Board.Tab.Words.Go, 55);
        press.VerticalAlignment = VerticalAlignment.Center;
        var timeRow = new Grid { ColumnDefinitions = new("*,Auto"), Children = { Say(L.TabTime, muted: true), _time } };
        Grid.SetColumn(_time, 1);
        _push.Height = 44;
        _at.Margin = new Thickness(0, 8, 0, 0);
        var grid = new Grid { Margin = Around, RowDefinitions = new("Auto,*,Auto") };
        var top = new StackPanel { Children = { _big, _at } };
        var foot = new Panel { Children = { timeRow, _push.View } };
        Grid.SetRow(press, 1);
        Grid.SetRow(foot, 2);
        grid.Children.AddRange([top, press, foot]);
        _fit = (w, h) =>
        {
            var track = Math.Clamp(h * 0.34, 56, 110);
            _track.Height = track;
            _track.CornerRadius = new CornerRadius(track / 2);
            _knob.Width = _knob.Height = track - 12;
            _knob.CornerRadius = new CornerRadius((track - 12) / 2);
            var way = w - (2 * Pad) - track;
            _knob.RenderTransform = TransformOperations.Parse($"translateX({(Board.Now.Phase switch { TabPhase.On => way, TabPhase.Wait => way / 2, _ => 0 }).ToString("0.#", CultureInfo.InvariantCulture)}px)");
            timeRow.IsVisible = Board.Instead == null;
            _push.View.IsVisible = Board.Instead != null;
        };
        return grid;
    }

    private Grid Round()
    {
        _ring = new TabRing(Fill);
        _ringText = TabParts.Words(Board.Tab.Words.Go, 20, Fill.OnAccent, Paint.Head, FontWeight.SemiBold, wrap: true);
        _ringText.TextAlignment = TextAlignment.Center;
        _ringText.HorizontalAlignment = HorizontalAlignment.Center;
        _ring.Children.Add(_ringText);
        var press = Press(_ring, Board.Toggle, Board.Tab.Words.Go, 200);
        press.HorizontalAlignment = HorizontalAlignment.Center;
        press.VerticalAlignment = VerticalAlignment.Center;
        _big.HorizontalAlignment = _at.HorizontalAlignment = HorizontalAlignment.Center;
        _big.TextAlignment = TextAlignment.Center;
        var grid = new Grid { Margin = Around, RowDefinitions = new("*,Auto") };
        var foot = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0), Children = { _big, _at } };
        Grid.SetRow(foot, 1);
        grid.Children.AddRange([press, foot]);
        _fit = (w, h) =>
        {
            var side = Math.Max(80, Math.Min(w - (2 * Pad), h - 150));
            _ring.Width = _ring.Height = side;
            _ringText.MaxWidth = side * 0.66;
            _ringText.FontSize = Math.Clamp(side * 0.1, 13, 22);
        };
        return grid;
    }

    protected override void Fit(double width, double height)
    {
        var big = Board.Instead != null || Board.Now.State.Problem
            ? Math.Clamp(width * 0.1, 20, 44)
            : Math.Clamp(Math.Min(width, height) * 0.11, 22, 44);
        _big.FontSize = Spec.Look == "line" ? 20 : big;
        _big.LineHeight = Math.Ceiling(_big.FontSize * 1.24);
        _fit?.Invoke(width, height);
    }

    public override void Update(TabSnapshot s)
    {
        var words = Board.Tab.Words;
        var instead = Board.Instead;
        // Something is wrong with a connection that is on: V2pn's verdict, never the provider's "connected".
        var big = instead != null ? TabSay.Big(s)
            : s.State.Problem && s.Phase != TabPhase.Off && s.Verdict.IsNotEmpty() ? s.Verdict
            : s.Phase switch { TabPhase.On => words.On, TabPhase.Wait => words.Wait, _ => words.Off };
        Cipher(_big, big);
        _push.Label = instead is { } what ? TabSay.MainLabel(what, s, words)
            : s.Phase switch { TabPhase.On => words.Stop, TabPhase.Wait => words.Cancel, _ => words.Go };
        var quiet = instead == null && s.Phase == TabPhase.On && Spec.Look is not ("switch" or "round");
        _push.Fill(quiet ? Fill.Step : Fill.Accent, quiet ? Fill.Ink : Fill.OnAccent);

        Set(_time, s.Phase == TabPhase.Off ? "0:00" : TabSay.Time(s.Since));
        // While something is wrong, or another server has the connection, V2pn does not know what sites see from here.
        Cipher(_sees, s.State.LocalOnly ? "—" : Board.Works ? s.ExitIp ?? L.TabServerAddress : s.Phase == TabPhase.Off && !s.State.Elsewhere ? s.HomeIp ?? L.TabYourAddress : "—");
        Set(_ping, s.Server == null ? "—" : TabSay.Ping(s.Server.Delay));
        Set(_speed, s.Phase == TabPhase.Off ? "—" : Fmt.Speed(s.Down));
        if (_facts != null)
        {
            _facts.Opacity = instead == null ? 1 : 0.45;
        }

        if (!Equals(_shown, s.Server))
        {
            _shown = s.Server;
            _atRow.Children.Clear();
            _at.IsVisible = s.Server != null;
            if (s.Server is { } server)
            {
                var flag = TabParts.Flag(server.Code);
                flag.Margin = new Thickness(0, 0, 9, 0);
                _atRow.Children.Add(flag);
                _atRow.Children.Add(Say(server.Country.IsNullOrEmpty() || server.Country == server.City ? server.City : $"{server.City}, {server.Country}"));
                Avalonia.Automation.AutomationProperties.SetName(_at, server.City);
            }
        }

        _dot.Fill = TabPaint.B(Board.Works ? Fill.Accent : s.State.Problem ? V2pnColor.Parse("#FF8C8C") : TabPaint.Mix(Fill.Ground, Fill.Ink, s.Phase == TabPhase.Wait ? 0.7 : 0.35));
        _glow.Background = Board.Works ? TabPaint.B(Fill.Accent, 0.25) : null;
        var state = (instead == null ? s.Phase : TabPhase.Off, instead != null, big);
        if (_state != state)
        {
            _state = state;
            if (_track != null)
            {
                _track.Background = TabPaint.B(state.Item1 == TabPhase.On ? Fill.Accent : Fill.Step);
            }
            if (_ring != null && _ringText != null)
            {
                _ring.Show(state.Item1);
                _ringText.Foreground = TabPaint.B(state.Item1 == TabPhase.On ? Fill.Ink : Fill.OnAccent);
            }
            FitAgain();
        }
        if (_ringText != null)
        {
            Set(_ringText, _push.Label);
        }
    }
}

/// <summary>The round button: a disc in the accent and a ring round it that fills as the connection comes up.</summary>
internal sealed class TabRing : Panel
{
    private readonly Avalonia.Controls.Shapes.Ellipse _base;
    private readonly Avalonia.Controls.Shapes.Ellipse _full;
    private readonly Avalonia.Controls.Shapes.Path _turn;
    private readonly Avalonia.Controls.Shapes.Ellipse _disc;
    private readonly TabFill _fill;

    public TabRing(TabFill fill)
    {
        _fill = fill;
        _base = new() { Stroke = TabPaint.B(fill.Line), StrokeThickness = 8 };
        _full = new() { Stroke = TabPaint.B(fill.Accent), StrokeThickness = 8, Opacity = 0 };
        _turn = new() { Classes = { "spinner" }, Stroke = TabPaint.B(fill.Accent), StrokeThickness = 8, IsVisible = false, VerticalAlignment = VerticalAlignment.Stretch, Width = double.NaN, Height = double.NaN };
        _disc = new() { Fill = TabPaint.B(fill.Accent) };
        if (Common.Motion.Enabled)
        {
            _full.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(400) }];
        }
        Children.AddRange([_base, _full, _turn, _disc]);
    }

    public void Show(TabPhase phase)
    {
        _turn.IsVisible = phase == TabPhase.Wait;
        _full.Opacity = phase == TabPhase.On ? 1 : 0;
        _disc.Fill = TabPaint.B(phase == TabPhase.On ? _fill.Step : _fill.Accent);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _disc.Margin = new Thickness(finalSize.Width * 0.11);
        _turn.Width = _turn.Height = finalSize.Width;
        return base.ArrangeOverride(finalSize);
    }
}

/// <summary>The provider's servers on V2pn's own map, with the way from the person to the one in use.</summary>
internal sealed class TabMapBlock : TabBlock
{
    private readonly TabMap _map;

    public TabMapBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _map = new TabMap(Fill, Paint.Text, board.Choose);
        Child = _map;
        Avalonia.Automation.AutomationProperties.SetName(this, L.TabMapOf);
    }

    public override void Update(TabSnapshot s) => _map.Show(s.Servers, s.Server, s.Home, Board.Instead != null || s.State.Problem ? TabPhase.Off : s.Phase);
}

/// <summary>Draws a piece of the world and the points on it. Every point is a real button, so it has a name and a tip.</summary>
internal sealed class TabMap : Panel
{
    private const double Hit = 30;
    private static readonly Dictionary<string, Geometry> Land = new(StringComparer.OrdinalIgnoreCase);

    private sealed record Spot(string Key, Point At, string Name, bool Chosen, IReadOnlyList<TabServer> Servers);

    private readonly Surface _surface;
    private readonly Canvas _hits = new();
    private readonly Action<string> _choose;
    private readonly V2pnColor _ring;
    private IReadOnlyList<TabServer>? _servers;
    private TabServer? _server;
    private MapPlace? _home;
    private List<Spot> _spots = [];

    public TabMap(TabFill fill, FontFamily font, Action<string> choose)
    {
        _choose = choose;
        _ring = fill.Ink;
        _surface = new Surface(fill, font) { Moved = PlaceHits };
        Children.AddRange([_surface, _hits]);
        ClipToBounds = true;
    }

    public void Show(IReadOnlyList<TabServer> servers, TabServer? server, MapPlace? home, TabPhase phase)
    {
        if (_servers == null || !Equals(_server, server) || !Equals(_home, home) || !servers.SequenceEqual(_servers))
        {
            (_servers, _server, _home) = (servers.ToList(), server, home);
            _spots = servers.Where(v => At(v) != null).GroupBy(v => v.Place is { } p ? $"{p.Lat:0.0}/{p.Lon:0.0}" : v.Code!)
                .Select(g => new Spot(g.Key, At(g.First())!.Value, g.First().City, server != null && g.Any(v => v.IndexId == server.IndexId), g.ToList())).ToList();
            _hits.Children.Clear();
            foreach (var spot in _spots)
            {
                var button = TabParts.Press(new Border { Background = Brushes.Transparent }, () => _choose(Best(spot).IndexId), spot.Name, Hit / 2, _ring);
                button.Width = button.Height = Hit;
                button.PointerEntered += (_, _) => _surface.Hover = spot.Key;
                button.PointerExited += (_, _) => _surface.Hover = null;
                _hits.Children.Add(button);
            }
            _surface.Show(_spots, server == null ? null : At(server), home == null ? null : WorldMap.Instance.Project(home.Lon, home.Lat));
            PlaceHits();
        }
        _surface.Phase = phase;
    }

    private static TabServer Best(Spot spot) => spot.Servers.FirstOrDefault(v => v.Selected)
        ?? spot.Servers.OrderBy(v => v.Delay > 0 ? v.Delay : int.MaxValue).First();

    private static Point? At(TabServer v) => v.Place is { } p ? WorldMap.Instance.Project(p.Lon, p.Lat) : WorldMap.Instance.Anchor(v.Code);

    private void PlaceHits()
    {
        foreach (var (spot, button) in _spots.Zip(_hits.Children))
        {
            var at = _surface.ToScreen(spot.At);
            Canvas.SetLeft(button, at.X - (Hit / 2));
            Canvas.SetTop(button, at.Y - (Hit / 2));
        }
    }

    private static Geometry? Outline(string code, MapCountry country)
    {
        if (!Land.TryGetValue(code, out var geometry))
        {
            try
            {
                geometry = StreamGeometry.Parse(country.Path);
            }
            catch (Exception ex)
            {
                Logging.SaveLog($"TabMap {code}", ex);
                return null;
            }
            Land[code] = geometry;
        }
        return geometry;
    }

    private sealed class Surface : Control
    {
        private readonly IBrush _land;
        private readonly IBrush _ground;
        private readonly IBrush _ink;
        private readonly IBrush _accent;
        private readonly IBrush _halo;
        private readonly FontFamily _font;
        private List<Spot> _spots = [];
        private Point? _server;
        private Point? _home;
        private Rect _view;
        private Rect _from;
        private Rect _to;
        private double _way;
        private double _wayFrom;
        private double _wayTo;
        private TimeSpan? _started;
        private bool _running;
        private TabPhase _phase;
        private string? _hover;

        public Surface(TabFill fill, FontFamily font)
        {
            _font = font;
            var land = TabPaint.Mix(fill.Ground, fill.Ink, 0.09);
            (_land, _ground, _ink, _accent, _halo) = (TabPaint.B(land), TabPaint.B(fill.Ground), TabPaint.B(fill.Ink), TabPaint.B(fill.Accent), TabPaint.B(land));
        }

        public Action? Moved { get; init; }

        public string? Hover
        {
            set
            {
                _hover = value;
                InvalidateVisual();
            }
        }

        public TabPhase Phase
        {
            set
            {
                if (_phase != value)
                {
                    _phase = value;
                    Go();
                }
            }
        }

        public void Show(List<Spot> spots, Point? server, Point? home)
        {
            (_spots, _server, _home) = (spots, server, home);
            Go();
        }

        public Point ToScreen(Point p) => _view.Width <= 0 ? default : new((p.X - _view.X) * Bounds.Width / _view.Width, (p.Y - _view.Y) * Bounds.Height / _view.Height);

        /// <summary>The person and the server together, with room round them, in the tile's own proportions.</summary>
        private Rect Wanted()
        {
            var (w, h) = (Bounds.Width, Bounds.Height);
            var b = _server ?? WorldMap.Instance.Project(15, 50);
            var a = _home ?? b;
            const double pad = 70;
            var wide = Math.Max(300, Math.Abs(a.X - b.X) + (pad * 2));
            var tall = Math.Max(190, Math.Abs(a.Y - b.Y) + (Point.Distance(a, b) * 0.1) + (pad * 1.6));
            if (wide / tall < w / h)
            {
                wide = tall * w / h;
            }
            else
            {
                tall = wide * h / w;
            }
            return new Rect(((a.X + b.X) / 2) - (wide / 2), ((a.Y + b.Y) / 2) - (tall / 2) - 8, wide, tall);
        }

        private void Go()
        {
            if (Bounds.Width <= 0 || Bounds.Height <= 0)
            {
                return;
            }
            _wayTo = _phase switch { TabPhase.On => 1, TabPhase.Wait => 0.4, _ => 0 };
            _to = Wanted();
            // Nothing to fly from, or nobody to see it: where it should be, at once.
            if (_view.Width <= 0 || !Common.Motion.Enabled || !IsEffectivelyVisible)
            {
                (_view, _way) = (_to, _wayTo);
                Moved?.Invoke();
                InvalidateVisual();
                return;
            }
            (_from, _wayFrom, _started) = (_view, _way, null);
            if (!_running)
            {
                _running = true;
                TopLevel.GetTopLevel(this)?.RequestAnimationFrame(Frame);
            }
        }

        private void Frame(TimeSpan now)
        {
            _started ??= now;
            var t = Math.Clamp((now - _started.Value).TotalMilliseconds / 900, 0, 1);
            var k = Common.Motion.Out.Ease(t);
            double Mid(double a, double b) => a + ((b - a) * k);
            _view = new Rect(Mid(_from.X, _to.X), Mid(_from.Y, _to.Y), Mid(_from.Width, _to.Width), Mid(_from.Height, _to.Height));
            _way = Mid(_wayFrom, _wayTo);
            InvalidateVisual();
            if (t < 1 && TopLevel.GetTopLevel(this) is { } top)
            {
                top.RequestAnimationFrame(Frame);
                return;
            }
            _running = false;
            Moved?.Invoke();
        }

        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            base.OnSizeChanged(e);
            if (Bounds.Width <= 0 || Bounds.Height <= 0)
            {
                return;
            }
            (_view, _to, _from) = (Wanted(), Wanted(), Wanted());
            _way = _wayFrom = _wayTo = _phase switch { TabPhase.On => 1, TabPhase.Wait => 0.4, _ => 0 };
            Moved?.Invoke();
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            if (_view.Width <= 0)
            {
                return;
            }
            var scale = Bounds.Width / _view.Width;
            context.FillRectangle(_ground, new Rect(Bounds.Size));
            using (context.PushTransform(Matrix.CreateTranslation(-_view.X, -_view.Y) * Matrix.CreateScale(scale, scale)))
            {
                var border = new Pen(_ground, 1.4 / scale, lineJoin: PenLineJoin.Round);
                foreach (var (code, country) in WorldMap.Instance.Countries)
                {
                    if (country.Bounds is [var x0, var y0, var x1, var y1] && _view.Intersects(new Rect(x0, y0, x1 - x0, y1 - y0)) && Outline(code, country) is { } land)
                    {
                        context.DrawGeometry(_land, border, land);
                    }
                }
            }
            if (_home is { } from && _server is { } to && _way > 0.01)
            {
                var (a, b) = (ToScreen(from), ToScreen(to));
                var bend = new Point((a.X + b.X) / 2, Math.Min(a.Y, b.Y) - (Point.Distance(a, b) * 0.22));
                static Point Between(Point p, Point q, double t) => p + ((q - p) * t);
                var first = Between(a, bend, _way);
                var way = new StreamGeometry();
                using (var g = way.Open())
                {
                    g.BeginFigure(a, false);
                    g.QuadraticBezierTo(first, Between(first, Between(bend, b, _way), _way));
                    g.EndFigure(false);
                }
                context.DrawGeometry(null, new Pen(_accent, 2.5, lineCap: PenLineCap.Round), way);
            }
            if (_home is { } me)
            {
                context.DrawEllipse(_ink, null, ToScreen(me), 5.5, 5.5);
            }
            var dot = new Pen(_ink, 2);
            foreach (var spot in _spots.Where(s => !s.Chosen))
            {
                context.DrawEllipse(_ground, dot, ToScreen(spot.At), 5, 5);
            }
            if (_server is { } chosen)
            {
                context.DrawEllipse(_accent, new Pen(_ground, 3), ToScreen(chosen), 9, 9);
            }
            Names(context);
        }

        // Each name goes to the right of its point, or to the left where the tile ends; one that would lie on another is left out.
        private void Names(DrawingContext context)
        {
            var taken = _spots.Select(s => ToScreen(s.At)).Select(p => new Rect(p.X - 7, p.Y - 7, 14, 14)).ToList();
            foreach (var spot in _spots.OrderByDescending(s => s.Key == _hover).ThenByDescending(s => s.Chosen))
            {
                var strong = spot.Chosen || spot.Key == _hover;
                var text = new FormattedText(spot.Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(_font, FontStyle.Normal, strong ? FontWeight.SemiBold : FontWeight.Medium), 13, _ink);
                var p = ToScreen(spot.At);
                var gap = spot.Chosen ? 15 : 11;
                var right = new Rect(p.X + gap, p.Y - (text.Height / 2), text.Width, text.Height);
                var left = right.WithX(p.X - gap - text.Width);
                bool Free(Rect r) => r.X > 6 && r.Right < Bounds.Width - 6 && r.Y > 2 && r.Bottom < Bounds.Height - 2 && !taken.Any(r.Intersects);
                var box = Free(right) ? right : Free(left) ? left : strong && spot.Chosen ? (right.Right < Bounds.Width - 6 ? right : left) : default;
                if (box.Width <= 0)
                {
                    continue;
                }
                taken.Add(box);
                if (text.BuildGeometry(box.Position) is { } letters)
                {
                    using (context.PushOpacity(strong ? 1 : 0.8))
                    {
                        context.DrawGeometry(null, new Pen(_halo, 3, lineJoin: PenLineJoin.Round), letters);
                        context.DrawText(text, box.Position);
                    }
                }
            }
        }
    }
}

/// <summary>You, the server, the sites: where the traffic goes and who sees what.</summary>
internal sealed class TabRouteBlock : TabBlock
{
    private readonly TextBlock _home;
    private readonly TextBlock _city;
    private readonly TextBlock _does;
    private readonly TextBlock _sites;
    private readonly TextBlock _delay;
    private readonly Border[] _ways;

    public TabRouteBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        (_home, _city, _does, _sites, _delay) = (Say(null, muted: true), Head("—", 18), Say(null, muted: true), Say(null, muted: true), Say(null, muted: true));
        _delay.FontFeatures = TabParts.Tabular;
        _ways = [Way(), Way()];
        _delay.HorizontalAlignment = HorizontalAlignment.Center;
        _delay.VerticalAlignment = VerticalAlignment.Center;
        _delay.Margin = new Thickness(0, 0, 0, 28);
        var row = new Grid { ColumnDefinitions = new("Auto,*,Auto,*,Auto"), ColumnSpacing = 18, VerticalAlignment = VerticalAlignment.Center };
        Control[] cells = [Stop(Head(L.TabYou, 18), _home), new Panel { Children = { _ways[0], _delay } }, Stop(_city, _does), _ways[1], Stop(Head(L.TabSites, 18), _sites)];
        for (var i = 0; i < cells.Length; i++)
        {
            Grid.SetColumn(cells[i], i);
            row.Children.Add(cells[i]);
        }
        Child = Column(Top(spec.Title), null, row);
    }

    protected override void Fit(double width, double height) => _delay.IsVisible = width >= 460;

    private static StackPanel Stop(TextBlock name, TextBlock does) => new() { VerticalAlignment = VerticalAlignment.Center, Children = { name, does } };

    private Border Way() => new() { Height = 3, CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Center, MinWidth = 24, Background = TabPaint.B(Fill.Line) };

    public override void Update(TabSnapshot s)
    {
        Set(_home, s.Home?.Name ?? L.TabYourAddress);
        Set(_city, s.Server?.City ?? "—");
        Set(_does, Board.Works ? L.TabEncrypts : s.Phase == TabPhase.Wait ? Board.Tab.Words.Wait : L.TabAside);
        Set(_sites, s.State.LocalOnly ? "—" : Board.Works ? L.TabSeeServer : s.Phase == TabPhase.Off && !s.State.Elsewhere ? L.TabSeeYou : "—");
        Set(_delay, s.Server is { Delay: > 0 } server ? TabSay.Ping(server.Delay) : null);
        var line = TabPaint.B(Board.Works ? Fill.Accent : Fill.Line);
        _ways[0].Background = _ways[1].Background = line;
    }
}

/// <summary>The speed or the ping now, with the last minute and a half under it.</summary>
internal sealed class TabSpeedBlock : TabBlock
{
    private readonly TextBlock _now;
    private readonly TextBlock _up;
    private readonly TabChart? _chart;
    private readonly TabSignChart? _signs;
    private readonly bool _ping;
    private double _size = 30;
    private double _width = 200;

    public TabSpeedBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _ping = spec.Look?.StartsWith("ping", StringComparison.Ordinal) ?? false;
        _now = Head("0", 30);
        _now.VerticalAlignment = VerticalAlignment.Bottom;
        _up = Say(null, muted: true);
        _up.VerticalAlignment = VerticalAlignment.Bottom;
        _up.FontFeatures = TabParts.Tabular;
        Control chart = spec.Look?.EndsWith("-ascii", StringComparison.Ordinal) == true ? _signs = new TabSignChart(Fill) : _chart = new TabChart(Fill);
        var top = new StackPanel { Margin = new Thickness(Pad, Pad, Pad, 0) };
        if (Top(spec.Title) is { } title)
        {
            top.Children.Add(title);
        }
        var row = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8, Children = { _now, _up } };
        Grid.SetColumn(_up, 1);
        top.Children.Add(row);
        var dock = new DockPanel { Children = { top, chart } };
        DockPanel.SetDock(top, Dock.Top);
        // The line runs from edge to edge of the tile, characters keep to its margins.
        chart.Margin = _signs == null ? new Thickness(0, 8, 0, 0) : new Thickness(Pad, 8, Pad, Pad);
        Child = dock;
    }

    protected override void Fit(double width, double height)
    {
        (_size, _width) = (Math.Clamp(Math.Min(width, height) * 0.17, 26, 46), width);
        _up.IsVisible = !_ping && width >= 330;
        // On the line the large number stands on.
        _up.Margin = new Thickness(0, 0, 0, Math.Round((_size - 14) * 0.25));
    }

    public override void Update(TabSnapshot s)
    {
        var on = s.Phase != TabPhase.Off;
        if (_ping)
        {
            Number(_now, s.Server is { Delay: > 0 } server ? server.Delay.ToString(CultureInfo.CurrentCulture) : "—", _size, _width - (2 * Pad), _width < 230 ? L.TabMs : L.TabMsToServer);
        }
        else
        {
            var speed = Fmt.Speed(on ? s.Down : 0);
            var cut = speed.LastIndexOf(' ');
            Number(_now, speed[..cut], _size, _width - (2 * Pad), speed[(cut + 1)..]);
            Set(_up, string.Format(L.TabUpload, Fmt.Speed(on ? s.Up : 0)));
        }
        var (data, least) = _ping ? (Board.Pings, 40d) : (Board.Speeds, 64d * 1024);
        _chart?.Show(data, Board.Works, least);
        _signs?.Show(data, Board.Works, least);
    }
}

/// <summary>A soft line over a pale fill: the last <see cref="TabBoard.Seconds"/> seconds.</summary>
internal sealed class TabChart(TabFill fill) : Control
{
    private double[] _data = [];
    private bool _on;
    private double _least;

    /// <param name="least">The top of the scale is never lower, so a trickle does not look like a flood.</param>
    public void Show(List<double> data, bool on, double least)
    {
        if (_on == on && _data.AsSpan().SequenceEqual(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(data)))
        {
            return;
        }
        (_data, _on, _least) = ([.. data], on, least);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var (w, h) = (Bounds.Width, Bounds.Height);
        // What is not known yet (NaN) is at the start only: the line begins where the knowledge does.
        var start = Array.FindIndex(_data, v => !double.IsNaN(v));
        if (start < 0 || _data.Length - start < 2 || w <= 0 || h <= 6)
        {
            return;
        }
        var top = Math.Max(_least, _data.Skip(start).Max()) * 1.15;
        Point At(int i) => new(w * i / (_data.Length - 1), h - 3 - (_data[i] / top * (h - 8)));
        StreamGeometry Draw(bool closed)
        {
            var geometry = new StreamGeometry();
            using var g = geometry.Open();
            g.BeginFigure(closed ? new Point(At(start).X, h) : At(start), closed);
            if (closed)
            {
                g.LineTo(At(start));
            }
            for (var i = start + 1; i < _data.Length; i++)
            {
                var (a, b) = (At(i - 1), At(i));
                var mid = (a.X + b.X) / 2;
                g.CubicBezierTo(new Point(mid, a.Y), new Point(mid, b.Y), b);
            }
            if (closed)
            {
                g.LineTo(new Point(w, h));
            }
            g.EndFigure(closed);
            return geometry;
        }
        context.DrawGeometry(TabPaint.B(fill.Accent, _on ? 0.16 : 0.06), null, Draw(closed: true));
        context.DrawGeometry(null, new Pen(TabPaint.B(fill.Ink, _on ? 1 : 0.35), 2.2, lineJoin: PenLineJoin.Round), Draw(closed: false));
    }
}

/// <summary>A thin bar: how much of something is left.</summary>
internal sealed class TabBar : Border
{
    private readonly Border _done;
    private double _share = -1;

    public TabBar(TabFill fill)
    {
        Height = 8;
        CornerRadius = new CornerRadius(4);
        ClipToBounds = true;
        Background = TabPaint.B(fill.Step);
        _done = new Border { HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(4), Background = TabPaint.B(fill.Accent) };
        Child = _done;
    }

    public double Share
    {
        get => _share;
        set
        {
            if (Math.Abs(_share - value) > 0.001)
            {
                _share = Math.Clamp(value, 0, 1);
                InvalidateArrange();
            }
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _done.Width = finalSize.Width * Math.Max(0, _share);
        return base.ArrangeOverride(finalSize);
    }
}

/// <summary>One number as large as the tile lets it be.</summary>
internal sealed class TabStatBlock : TabBlock
{
    private readonly TextBlock _value;
    private readonly TextBlock _label;
    private readonly TabBar _bar;
    private double _size = 40;
    private double _width = 200;
    private double _height = 100;
    private bool _hasBar;

    public TabStatBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _value = Head("—", 40);
        _value.VerticalAlignment = VerticalAlignment.Top;
        _label = Say(spec.Title, muted: true, wrap: true);
        _bar = new TabBar(Fill) { Margin = new Thickness(0, 0, 0, 10) };
        var foot = new StackPanel { Children = { _bar, _label } };
        Child = Column(null, foot, _value);
    }

    protected override void Fit(double width, double height)
    {
        (_width, _height) = (width, height);
        _size = height < 130 ? height * 0.36 : Math.Clamp(Math.Min(height * 0.46, width * 0.24), 28, 92);
        _bar.IsVisible = _hasBar && height > 150;
        _value.Tag = null;
        Update(Board.Now);
    }

    public override void Update(TabSnapshot s)
    {
        var info = s.Info is { HasUserInfo: true } told ? told : null;
        double? share = null;
        var (value, label) = Spec.Look switch
        {
            "days" => info == null ? (L.TabNoData, L.TabNoTerm)
                : V2pnTabRules.DaysOf(info, DateTimeOffset.Now) is not { } days ? ("∞", L.TabNeverEnds)
                : info.Expire <= DateTimeOffset.Now.ToUnixTimeSeconds() ? ("0", string.Format(L.TabWasUntil, TabSay.Date(info.Expire)))
                : (days.ToString(CultureInfo.CurrentCulture), L.TabDaysToPay(days)),
            "ping" => (s.Server is { Delay: > 0 } server ? server.Delay.ToString(CultureInfo.CurrentCulture) : "—", L.TabMsToServer),
            "down" => (Fmt.Speed(s.Phase == TabPhase.Off ? 0 : s.Down), L.TabDownNow),
            "time" => (Board.Works ? TabSay.Time(s.Since) : "0:00", L.TabProtected),
            _ => info == null ? (L.TabNoData, L.TabNoLeft)
                : info.Total > 0 ? (Fmt.Bytes(TabSay.Left(info)), string.Format(L.TabLeftOf, Fmt.Bytes(info.Total)))
                : (Fmt.Bytes(info.Upload + info.Download), L.TabUsedNoLimit),
        };
        if (Spec.Look == "left")
        {
            share = V2pnTabRules.LeftOf(info);
        }
        var hasBar = share != null;
        if (hasBar != _hasBar)
        {
            _hasBar = hasBar;
            _bar.IsVisible = hasBar && _height > 150;
        }
        _bar.Share = share ?? 0;
        // Words in the number's place stay words: smaller, whole.
        var words = value == L.TabNoData;
        Number(_value, words ? value.Replace(' ', '\u00A0') : value, words ? Math.Clamp(_width * 0.12, 18, 30) : _size, _width - (2 * Pad));
        Set(_label, Spec.Title.IsNullOrEmpty() || words ? label : Spec.Title);
    }
}
