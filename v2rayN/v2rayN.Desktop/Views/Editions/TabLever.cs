using Avalonia.Layout;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>
/// The main button as a switch on a wall ("connect" with the look "lever"): the handle is pulled up with the mouse or
/// pressed, three lights go on as the connection comes up. When the connection stops working the handle slips to the
/// middle by itself, and when there is none it falls.
/// </summary>
internal sealed class TabLeverBlock : TabBlock
{
    private readonly TextBlock _big;
    private string _says = string.Empty;
    private readonly TextBlock _under;
    private readonly TextBlock _time;
    private readonly TextBlock _sees;
    private readonly Avalonia.Controls.Shapes.Ellipse _dot = new() { Width = 10, Height = 10, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _glow;
    private readonly TabLever _lever;
    private readonly Button _press;
    private readonly Control _facts;
    private readonly TabPush _push;
    private double _width = 300;
    private double _height = 400;

    public TabLeverBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _big = Head(board.Tab.Words.Off, 34, wrap: true);
        _under = Say(null, muted: true);
        _time = Say("0:00", muted: true);
        _time.FontFeatures = TabParts.Tabular;
        _sees = Say(null, weight: FontWeight.Medium);
        _sees.FontFeatures = TabParts.Tabular;
        _glow = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Child = _dot, VerticalAlignment = VerticalAlignment.Center };
        _lever = new TabLever(Fill, Pull) { Margin = new Thickness(0, 12) };
        _press = Press(_lever, Pressed, board.Tab.Words.Go, 12);
        _press.VerticalAlignment = VerticalAlignment.Stretch;
        _press.VerticalContentAlignment = VerticalAlignment.Stretch;

        var sees = new Grid { Height = 40, ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12, Children = { Say(L.TabSitesSee, muted: true), _sees } };
        Grid.SetColumn(_sees, 1);
        _facts = new StackPanel { Children = { Line(), sees } };
        _push = Push(board.Tab.Words.Go, board.Toggle, 46, 15);
        var top = new StackPanel
        {
            Spacing = 4,
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, Margin = new Thickness(-1, 0, 0, 2), Children = { _glow, _time } }, _big, _under },
        };
        Child = Column(top, new Panel { Children = { _facts, _push.View } }, _press);
    }

    /// <summary>Where the light comes from: the knob of the handle.</summary>
    public Point? Light(Visual of) => _lever.IsEffectivelyVisible ? _lever.TranslatePoint(_lever.Knob, of) : null;

    private void Pressed()
    {
        if (!_lever.WasPulled)
        {
            _lever.Follow(Board.Now.Phase == TabPhase.Off && Board.Instead == null);
            Board.Toggle();
        }
    }

    /// <summary>The handle was pulled over the middle and let go.</summary>
    private void Pull(bool up)
    {
        if (up != (Board.Now.Phase != TabPhase.Off))
        {
            Board.Toggle();
        }
    }

    protected override void Fit(double width, double height)
    {
        (_width, _height) = (width, height);
        var wide = width - (2 * Pad);
        var most = Math.Clamp(Math.Min(width, height) * 0.1, 20, 42);
        // V2pn's own words for what is wrong may take two lines, the provider's for its states keep to one.
        var words = Board.Tab.Words;
        if (_says == words.On || _says == words.Off || _says == words.Wait)
        {
            foreach (var word in new[] { words.On, words.Off, words.Wait })
            {
                var text = new FormattedText(word, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(_big.FontFamily, FontStyle.Normal, _big.FontWeight), most, null);
                most = text.Width > wide ? Math.Max(16, Math.Floor(most * wide / text.Width)) : most;
            }
        }
        else
        {
            most = Math.Min(most, 26);
        }
        _big.FontSize = most;
        _big.LineHeight = Math.Ceiling(most * 1.22);
        _facts.IsVisible = Board.Instead == null && height >= 320;
        _push.View.IsVisible = Board.Instead != null;
        _under.IsVisible = height >= 260;
    }

    public override void Update(TabSnapshot s)
    {
        var words = Board.Tab.Words;
        var instead = Board.Instead;
        var wrong = s.State.Problem && s.Phase != TabPhase.Off;
        var big = instead != null ? TabSay.Big(s)
            : wrong && s.Verdict.IsNotEmpty() ? s.Verdict
            : s.Phase switch { TabPhase.On => words.On, TabPhase.Wait => words.Wait, _ => words.Off };
        var place = s.Server is { } server ? server.Delay > 0 ? $"{server.City}, {TabSay.Ping(server.Delay)}" : server.City : null;
        _says = big;
        Cipher(_big, big);
        Cipher(_under, instead != null ? place : Board.Race != null ? L.TabPicking : s.Phase == TabPhase.Off ? L.TabLeverHint : place);
        Set(_time, s.Phase == TabPhase.Off ? "0:00" : TabSay.Time(s.Since));
        Cipher(_sees, s.State.LocalOnly ? "—" : Board.Works ? s.ExitIp ?? L.TabServerAddress : s.Phase == TabPhase.Off && !s.State.Elsewhere ? s.HomeIp ?? L.TabYourAddress : "—");
        if (instead is { } what)
        {
            _push.Label = TabSay.MainLabel(what, s, words);
        }
        _dot.Fill = TabPaint.B(Board.Works ? Fill.Accent : s.State.Problem ? V2pnColor.Parse("#FF8C8C") : TabPaint.Mix(Fill.Ground, Fill.Ink, s.Phase == TabPhase.Wait ? 0.7 : 0.35));
        _glow.Background = Board.Works ? TabPaint.B(Fill.Accent, 0.25) : null;
        _lever.Show(instead != null ? TabPhase.Off : s.Phase, wrong);
        Avalonia.Automation.AutomationProperties.SetName(_press, instead is { } way ? TabSay.MainLabel(way, s, words) : s.Phase switch { TabPhase.On => words.Stop, TabPhase.Wait => words.Cancel, _ => words.Go });
        Fit(_width, _height);
    }
}

/// <summary>The switch itself. Its drawings are renders of one thing in 25 positions of the handle, made of characters (tools/signs).</summary>
internal sealed class TabLever : SignControl
{
    /// <summary>The way of the handle, as a share of the drawing's height.</summary>
    private const double Way = 0.5;

    /// <summary>A pull is believed this long: the connection is not up the moment the handle is.</summary>
    private const double Patience = 2.5;

    private readonly Action<bool> _pulled;
    private readonly (string[] Lines, int[][] Knob)[] _frames;
    private double _at = -1;
    private double _speed;
    private double _to = -1;
    private double _last;
    private (double Y, double At, bool Moved)? _held;
    private (bool Up, double Since)? _follow;
    private TabPhase? _phase;
    private double _waits;
    private bool _wrong;

    public TabLever(TabFill fill, Action<bool> pulled)
        : base(fill)
    {
        _pulled = pulled;
        _frames = [.. TabSignArt.Instance.Lever.Frames.Select(f => (f.Art.Split('\n'), f.Knob))];
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    /// <summary>The last press was the end of a pull, so it is not a press too.</summary>
    public bool WasPulled { get; private set; }

    public Point Knob
    {
        get
        {
            var (high, at) = Place;
            var knob = _frames[Frame].Knob;
            return knob.Length == 0 ? new Point(Bounds.Width / 2, Bounds.Height / 2)
                : new Point(at.X + (knob.Average(s => (s[1] + s[2]) / 2d) * high * TabSigns.Wide), at.Y + (knob.Average(s => s[0] + 0.5) * high));
        }
    }

    private int Frame => Math.Clamp((int)Math.Round((_at + 1) / 2 * (_frames.Length - 1)), 0, _frames.Length - 1);

    private (double High, Point At) Place
    {
        get
        {
            var art = TabSignArt.Instance.Lever;
            var high = Math.Min(Math.Min(Bounds.Width / (art.Cols * TabSigns.Wide), Bounds.Height / art.Rows), 16);
            return (high, new Point((Bounds.Width - (art.Cols * high * TabSigns.Wide)) / 2, (Bounds.Height - (art.Rows * high)) / 2));
        }
    }

    private bool Moving => _held == null && (Math.Abs(_at - _to) > 0.004 || Math.Abs(_speed) > 0.05);

    protected override int Pace => Moving ? 30 : _phase == TabPhase.Wait ? 160 : 0;

    /// <summary>The handle goes where it was sent, ahead of the connection.</summary>
    public void Follow(bool up)
    {
        _follow = (up, Seconds);
        Aim();
    }

    public void Show(TabPhase phase, bool wrong)
    {
        if (_phase != phase || _wrong != wrong)
        {
            var first = _phase == null;
            (_phase, _wrong) = (phase, wrong);
            _waits = Seconds;
            Aim();
            if (first || !Motion.Enabled)
            {
                (_at, _speed) = (_to, 0);
            }
            InvalidateVisual();
        }
        Aim();
        Wake();
    }

    private void Aim()
    {
        var to = _phase switch { null or TabPhase.Off => -1d, TabPhase.On when _wrong => 0, _ => 1 };
        if (_follow is { } follow)
        {
            if (Seconds - follow.Since > Patience || follow.Up == (_phase != TabPhase.Off))
            {
                _follow = null;
            }
            else
            {
                to = follow.Up ? 1 : -1;
            }
        }
        if (to != _to)
        {
            _to = to;
            _last = 0;
            Wake();
        }
        if (!Motion.Enabled && _held == null)
        {
            (_at, _speed) = (_to, 0);
        }
    }

    protected override void Step()
    {
        var now = Seconds;
        var passed = _last == 0 ? 0.03 : Math.Min(0.08, now - _last);
        _last = now;
        if (!Moving)
        {
            return;
        }
        // Small steps, or the spring would blow up when a picture comes late.
        for (var left = passed; left > 0; left -= 0.01)
        {
            var dt = Math.Min(0.01, left);
            _speed += (((_to - _at) * 230) - (_speed * 15)) * dt;
            _at += _speed * dt;
            // It hits the end of its slot and bounces a little.
            if (_at is > 1 or < -1)
            {
                _at = Math.Clamp(_at, -1, 1);
                _speed *= Math.Abs(_speed) < 0.5 ? 0 : -0.34;
            }
        }
        if (!Moving)
        {
            (_at, _speed) = (_to, 0);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        WasPulled = false;
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _held = (e.GetPosition(this).Y, _at, false);
        }
        base.OnPointerPressed(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_held is not { } held)
        {
            return;
        }
        var way = held.Y - e.GetPosition(this).Y;
        if (held.Moved || Math.Abs(way) > 4)
        {
            _held = held with { Moved = true };
            _at = Math.Clamp(held.At + (way / (Place.High * TabSignArt.Instance.Lever.Rows * Way / 2)), -1, 1);
            _speed = 0;
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        Drop(true);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        Drop(false);
    }

    private void Drop(bool letGo)
    {
        if (_held is not { } held)
        {
            return;
        }
        _held = null;
        if (held.Moved)
        {
            WasPulled = true;
            // The press of this very pull comes before this; the next one, by a key too, is a press.
            Dispatcher.UIThread.Post(() => WasPulled = false);
            if (letGo)
            {
                Follow(_at > 0);
                _pulled(_at > 0);
            }
        }
        Renew();
    }

    public override void Render(DrawingContext context)
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }
        var art = TabSignArt.Instance.Lever;
        var (lines, knob) = _frames[Frame];
        Sheet.Size(art.Cols, art.Rows);
        for (var y = 0; y < lines.Length; y++)
        {
            for (var x = 0; x < lines[y].Length; x++)
            {
                Sheet.Put(x, y, lines[y][x]);
            }
        }
        // The lights come one by one; the last one only when V2pn has seen the connection work.
        var waited = Seconds - _waits;
        for (var i = 0; i < art.Lamps.Length; i++)
        {
            if (_phase == TabPhase.On ? !_wrong
                : _phase == TabPhase.Wait && (waited > (i + 1) * 0.6 && i < art.Lamps.Length - 1 || (i == Math.Min(art.Lamps.Length - 1, (int)(waited / 0.6)) && (int)(waited / 0.16) % 2 == 0)))
            {
                Light(art.Lamps[i]);
            }
        }
        if (_at > 0.55 && _phase is not (null or TabPhase.Off) || _held is { Moved: true } && _at > 0.55)
        {
            Light(knob);
        }
        var (high, at) = Place;
        Sheet.Draw(context, at, high, Tones);
    }

    private void Light(int[][] spans)
    {
        foreach (var span in spans)
        {
            for (var x = span[1]; x < span[2]; x++)
            {
                Sheet.Put(x, span[0], Sheet[x, span[0]], SignSheet.Lamp);
            }
        }
    }
}
