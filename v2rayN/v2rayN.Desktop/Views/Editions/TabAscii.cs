using System.Runtime.InteropServices;
using Avalonia.Layout;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>
/// A drawing of the provider's made of characters: whole in a tile of any shape, in the tile's ink. Its lamps light up
/// in the accent as the connection comes up; with "wires" a current runs along the drawing while the VPN is on, and "fly"
/// leaves through the window when the provider's chat is opened.
/// </summary>
internal sealed class TabAsciiBlock : TabBlock
{
    private readonly TabAscii _art;

    public TabAsciiBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _art = new TabAscii(spec.Art, spec.Lit, Fill, spec.Look == "wires") { Margin = Around };
        Child = _art;
    }

    /// <summary>The drawing that flies, for the one that carries it through the window (<see cref="TabLight"/>).</summary>
    public TabAscii? Flies => Spec.Look == "fly" ? _art : null;

    public override void Update(TabSnapshot s) =>
        _art.Show(Spec.Look is "always" or "fly" || Board.Works ? TabPhase.On : s.Phase == TabPhase.Wait && Board.Instead == null ? TabPhase.Wait : TabPhase.Off);
}

/// <summary>The drawing itself. Under the pointer its characters grow darker and light up, as under a magnifying glass.</summary>
internal sealed class TabAscii : SignControl
{
    private const int Steps = 12;
    private const double Largest = 22;

    /// <summary>The radius of the glass, in columns.</summary>
    private const double Glass = 8;

    /// <summary>One wave of the current in cells along the wire, and how much of it is lit.</summary>
    private const double Wave = 38;
    private const double Crest = 4;

    private const double Return = 0.6;

    /// <summary>Coarse to fine: the drawing comes into focus when its screen opens.</summary>
    private static readonly int[] Grains = [5, 4, 3, 2, 1];

    private readonly string[] _lines;
    private readonly (int X, int Y)[] _lamps;
    private readonly Dictionary<(int X, int Y), int>? _far;
    private int _focus = Grains.Length - 1;
    private TabPhase? _phase;
    private int _from;
    private int _to;
    private Point? _pointer;
    private bool _away;
    private double _back = double.MinValue;

    public TabAscii(IReadOnlyList<string> art, IReadOnlyList<string> lit, TabFill fill, bool wires)
        : base(fill)
    {
        _lines = [.. art];
        Cols = Math.Max(1, _lines.Select(l => l.Length).DefaultIfEmpty(1).Max());
        // A row of things lights up from left to right, anything else from the top.
        var lamps = lit.SelectMany((l, y) => l.Select((c, x) => (c, x, y))).Where(v => v.c == '1' && At(v.x, v.y) != ' ').Select(v => (X: v.x, Y: v.y));
        _lamps = [.. Cols * TabSigns.Wide > _lines.Length * 2 ? lamps.OrderBy(v => v.X).ThenBy(v => v.Y) : lamps.OrderBy(v => v.Y).ThenBy(v => v.X)];
        _far = wires ? Along() : null;
        PointerMoved += (_, e) =>
        {
            _pointer = e.GetPosition(this);
            InvalidateVisual();
        };
        PointerExited += (_, _) =>
        {
            _pointer = null;
            InvalidateVisual();
        };
    }

    public int Cols { get; }

    public int Rows => _lines.Length;

    /// <summary>The drawing is on its way through the window: its place is empty until it comes back.</summary>
    public bool Away
    {
        get => _away;
        set
        {
            if (_away != value)
            {
                _away = value;
                _back = value ? double.MinValue : Seconds;
                Renew();
            }
        }
    }

    /// <summary>The height of a character and where the first one stands.</summary>
    public (double High, Point At) Place
    {
        get
        {
            var high = Math.Min(Math.Min(Bounds.Width / (Cols * TabSigns.Wide), Bounds.Height / Math.Max(1, _lines.Length)), Largest);
            return (high, new Point((Bounds.Width - (Cols * high * TabSigns.Wide)) / 2, (Bounds.Height - (_lines.Length * high)) / 2));
        }
    }

    private bool Flows => _far != null && _phase == TabPhase.On && _to >= _lamps.Length && Motion.Enabled;

    private bool Returns => Seconds - _back < Return;

    protected override int Pace => _away ? 0
        : Returns ? 33
        : _focus < Grains.Length - 1 || (_lamps.Length > 0 && (_phase == TabPhase.Wait || (_phase == TabPhase.On && _to < _lamps.Length))) ? 90
        : Flows && Active ? 90 : 0;

    public char At(int x, int y) => y >= 0 && y < _lines.Length && x >= 0 && x < _lines[y].Length ? _lines[y][x] : ' ';

    public void Show(TabPhase phase)
    {
        if (_phase == phase)
        {
            Wake();
            return;
        }
        var first = _phase == null;
        _phase = phase;
        if (phase == TabPhase.Off || first || !Motion.Enabled)
        {
            // What is on already when the screen opens is simply on.
            (_from, _to) = (0, phase == TabPhase.On ? _lamps.Length : phase == TabPhase.Wait ? _lamps.Length / 2 : 0);
        }
        else if (phase == TabPhase.On)
        {
            _from = 0;
        }
        Renew();
    }

    protected override void Step()
    {
        if (_focus < Grains.Length - 1)
        {
            _focus++;
            return;
        }
        var step = Math.Max(1, (_lamps.Length + Steps - 1) / Steps);
        if (_phase == TabPhase.On)
        {
            _to = Math.Min(_lamps.Length, _to + step);
        }
        else if (_phase == TabPhase.Wait && _lamps.Length > 0)
        {
            // A third of the lamps runs through all of them, again and again.
            var run = Math.Max(step, _lamps.Length / 3);
            _to = _to >= _lamps.Length + run ? step : _to + step;
            _from = Math.Max(0, _to - run);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _focus = Motion.Enabled && _lines.Length >= 12 ? 0 : Grains.Length - 1;
        base.OnAttachedToVisualTree(e);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _focus = Grains.Length - 1;
        _pointer = null;
    }

    /// <summary>How far every cell is from the drawing's largest light along the drawing itself: the way the current goes.</summary>
    private Dictionary<(int X, int Y), int> Along()
    {
        var left = _lamps.ToHashSet();
        List<(int X, int Y)> largest = [];
        while (left.Count > 0)
        {
            var group = Reach([left.First()], left.Contains).Keys.ToList();
            left.ExceptWith(group);
            largest = group.Count > largest.Count ? group : largest;
        }
        return Reach(largest.Count > 0 ? largest : [(Cols / 2, _lines.Length / 2)], c => At(c.X, c.Y) != ' ');
    }

    private static Dictionary<(int X, int Y), int> Reach(IEnumerable<(int X, int Y)> start, Func<(int X, int Y), bool> there)
    {
        var far = start.ToDictionary(c => c, _ => 0);
        var queue = new Queue<(int X, int Y)>(far.Keys);
        while (queue.TryDequeue(out var c))
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -2; dx <= 2; dx++)
                {
                    var next = (c.X + dx, c.Y + dy);
                    if (there(next) && far.TryAdd(next, far[c] + 1))
                    {
                        queue.Enqueue(next);
                    }
                }
            }
        }
        return far;
    }

    public override void Render(DrawingContext context)
    {
        if (_lines.Length == 0 || Bounds.Width <= 0 || Bounds.Height <= 0 || _away)
        {
            return;
        }
        var every = Grains[_focus];
        var (high, at) = Place;
        if (Returns)
        {
            // It comes back from below, the way it left.
            var k = Math.Pow(1 - ((Seconds - _back) / Return), 2);
            at += new Point(-k * Bounds.Width, k * Bounds.Height * 0.6);
        }
        Sheet.Size((Cols + every - 1) / every, (_lines.Length + every - 1) / every);
        for (var y = 0; y < Sheet.Rows; y++)
        {
            for (var x = 0; x < Sheet.Cols; x++)
            {
                Sheet.Put(x, y, every == 1 ? At(x, y) : Coarse(x * every, y * every, every));
            }
        }
        for (var i = Math.Max(0, _from); i < Math.Min(_to, _lamps.Length); i++)
        {
            var (x, y) = (_lamps[i].X / every, _lamps[i].Y / every);
            Sheet.Put(x, y, Sheet[x, y], SignSheet.Lamp);
        }
        if (every == 1 && Flows)
        {
            var now = Seconds * 24;
            foreach (var ((x, y), far) in _far!)
            {
                if (far > 0 && (((far - now) % Wave) + Wave) % Wave > Wave - Crest)
                {
                    Sheet.Put(x, y, TabSignArt.Instance.Darker(At(x, y), 6), SignSheet.Lamp);
                }
            }
        }
        if (every == 1 && _pointer is { } pointer)
        {
            Magnify(pointer, high, at);
        }
        Sheet.Draw(context, at, high * every, Tones);
    }

    private void Magnify(Point pointer, double high, Point at)
    {
        var (px, py) = ((pointer.X - at.X) / (high * TabSigns.Wide), (pointer.Y - at.Y) / high);
        for (var y = (int)(py - Glass); y <= py + Glass; y++)
        {
            for (var x = (int)(px - Glass); x <= px + Glass; x++)
            {
                var d = Math.Sqrt(Math.Pow(x + 0.5 - px, 2) + Math.Pow((y + 0.5 - py) / TabSigns.Wide, 2)) / Glass;
                if (d < 1 && At(x, y) is var sign and not ' ')
                {
                    Sheet.Put(x, y, TabSignArt.Instance.Darker(sign, (int)Math.Round((1 - d) * 14)), d < 0.72 ? SignSheet.Lamp : SignSheet.Ink);
                }
            }
        }
    }

    /// <summary>One character for a square of them: the one there is most of, or nothing where the square is mostly empty.</summary>
    private char Coarse(int x0, int y0, int every)
    {
        var count = new Dictionary<char, int>();
        for (var y = y0; y < y0 + every; y++)
        {
            for (var x = x0; x < x0 + every; x++)
            {
                if (At(x, y) is var sign and not ' ')
                {
                    count[sign] = count.GetValueOrDefault(sign) + 1;
                }
            }
        }
        return count.Values.Sum() * 5 >= every * every * 2 ? count.MaxBy(c => c.Value).Key : ' ';
    }
}

/// <summary>The graph of <see cref="TabSpeedBlock"/> in characters: the line by its slope, what is under it filled.</summary>
internal sealed class TabSignChart : SignControl
{
    private const double High = 8;
    private const string Body = ".:;+xX%@";

    private double[] _data = [];
    private bool _on;
    private double _least;

    public TabSignChart(TabFill fill)
        : base(fill) => IsHitTestVisible = false;

    protected override int Pace => 0;

    /// <param name="least">The top of the scale is never lower, so a trickle does not look like a flood.</param>
    public void Show(List<double> data, bool on, double least)
    {
        if (_on == on && _data.AsSpan().SequenceEqual(CollectionsMarshal.AsSpan(data)))
        {
            return;
        }
        (_data, _on, _least) = ([.. data], on, least);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var start = Array.FindIndex(_data, v => !double.IsNaN(v));
        Sheet.Size((int)(Bounds.Width / (High * TabSigns.Wide)), (int)(Bounds.Height / High));
        var (cols, rows) = (Sheet.Cols, Sheet.Rows);
        if (start < 0 || _data.Length - start < 2 || cols < 4 || rows < 2)
        {
            return;
        }
        var first = (int)Math.Ceiling(start * (cols - 1.0) / (_data.Length - 1));
        var top = Math.Max(_least, _data.Skip(start).Max()) * 1.15;
        // The level at every half of a column, in quarters of a row: the parts Coast knows a cell by.
        var levels = new double[cols * 2];
        for (var x = first * 2; x < levels.Length; x++)
        {
            var at = x * (_data.Length - 1.0) / (levels.Length - 1);
            var i = Math.Clamp((int)at, start, _data.Length - 2);
            var k = Math.Clamp(at - i, 0, 1);
            levels[x] = 1 + ((_data[i] + ((_data[i + 1] - _data[i]) * k * k * (3 - (2 * k)))) / top * ((rows * 4) - 2));
        }
        var coast = TabSignArt.Instance.Coast;
        for (var x = first; x < cols; x++)
        {
            var (a, b) = (levels[x * 2], levels[(x * 2) + 1]);
            var full = (int)(Math.Min(a, b) / 4);
            for (var y = 0; y < rows && y * 4 < Math.Max(a, b); y++)
            {
                if (y < full)
                {
                    // Darker towards the foot, so that a tall wave has a body.
                    Sheet.Put(x, rows - 1 - y, Body[Math.Clamp((int)((1 - ((y + 0.5) / full)) * 5) + 2, 0, Body.Length - 1)], _on ? SignSheet.Lamp : SignSheet.Faint);
                    continue;
                }
                var bits = 0;
                for (var q = 0; q < 4; q++)
                {
                    var level = (y * 4) + 3 - q;
                    bits |= (level < a ? 1 << (q * 2) : 0) | (level < b ? 2 << (q * 2) : 0);
                }
                Sheet.Put(x, rows - 1 - y, coast[bits], _on ? SignSheet.Ink : SignSheet.Faint);
            }
        }
        Sheet.Draw(context, new Point((Bounds.Width - (cols * High * TabSigns.Wide)) / 2, Bounds.Height - (rows * High)), High, Tones);
    }
}

/// <summary>The speed as on a board of lamps: large digits made of characters, the last minute and a half behind them.</summary>
internal sealed class TabBoardBlock : TabBlock
{
    private readonly TabSignChart _chart;
    private readonly TabDigits _digits;
    private readonly TextBlock _unit;

    public TabBoardBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _chart = new TabSignChart(Fill);
        _digits = new TabDigits(Fill);
        _unit = Say(null, muted: true);
        _unit.VerticalAlignment = VerticalAlignment.Bottom;
        // The number stands on clean ground, whatever the graph behind it does.
        var front = new Border
        {
            Background = TabPaint.B(Fill.Ground),
            Padding = new Thickness(0, 0, 12, 6),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _digits, _unit } },
        };
        Child = Column(Top(spec.Title), null, new Panel { Children = { _chart, front } });
    }

    protected override void Fit(double width, double height) => _digits.High = Math.Clamp(Math.Min(height * 0.46, width * 0.2) / TabDigits.Rows, 5, 13);

    public override void Update(TabSnapshot s)
    {
        var speed = Fmt.Speed(s.Phase == TabPhase.Off ? 0 : s.Down);
        var cut = speed.LastIndexOf(' ');
        _digits.Show(speed[..cut]);
        Set(_unit, speed[(cut + 1)..]);
        _chart.Show(Board.Speeds, Board.Works, 64d * 1024);
        Avalonia.Automation.AutomationProperties.SetName(this, speed);
    }
}

/// <summary>A number in dots of two characters; a dot that has just come flickers once.</summary>
internal sealed class TabDigits : SignControl
{
    public const int Rows = 7;
    private const double Flicker = 0.28;

    private static readonly Dictionary<char, string[]> Shapes = new()
    {
        ['0'] = ["01110", "10001", "10011", "10101", "11001", "10001", "01110"],
        ['1'] = ["010", "110", "010", "010", "010", "010", "111"],
        ['2'] = ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
        ['3'] = ["01110", "10001", "00001", "00110", "00001", "10001", "01110"],
        ['4'] = ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
        ['5'] = ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
        ['6'] = ["01110", "10000", "10000", "11110", "10001", "10001", "01110"],
        ['7'] = ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
        ['8'] = ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
        ['9'] = ["01110", "10001", "10001", "01111", "00001", "00001", "01110"],
        [','] = ["00", "00", "00", "00", "00", "11", "01"],
        ['.'] = ["0", "0", "0", "0", "0", "0", "1"],
        [' '] = ["0", "0", "0", "0", "0", "0", "0"],
    };

    private string _text = string.Empty;
    private HashSet<(int X, int Y)> _dots = [];
    private HashSet<(int X, int Y)> _fresh = [];
    private double _since;
    private double _high = 10;

    public TabDigits(TabFill fill)
        : base(fill) => IsHitTestVisible = false;

    public double High
    {
        set
        {
            if (Math.Abs(_high - value) > 0.01)
            {
                _high = value;
                InvalidateMeasure();
            }
        }
    }

    private int Cols => _dots.Count == 0 ? 0 : _dots.Max(d => d.X) + 1;

    protected override int Pace => _fresh.Count > 0 ? 50 : 0;

    protected override void Step()
    {
        if (Seconds - _since > Flicker)
        {
            _fresh = [];
        }
    }

    public void Show(string text)
    {
        if (text == _text)
        {
            return;
        }
        var dots = new HashSet<(int X, int Y)>();
        var left = 0;
        foreach (var shape in text.Select(c => Shapes.GetValueOrDefault(c, Shapes[' '])))
        {
            for (var y = 0; y < Rows; y++)
            {
                for (var x = 0; x < shape[y].Length; x++)
                {
                    if (shape[y][x] == '1')
                    {
                        dots.Add(((left + x) * 2, y));
                        dots.Add((((left + x) * 2) + 1, y));
                    }
                }
            }
            left += shape[0].Length + 1;
        }
        (_fresh, _since) = (_text.Length == 0 || !Motion.Enabled ? [] : [.. dots.Except(_dots)], Seconds);
        (_text, _dots) = (text, dots);
        InvalidateMeasure();
        Renew();
    }

    protected override Size MeasureOverride(Size availableSize) => new(Cols * _high * TabSigns.Wide, Rows * _high);

    public override void Render(DrawingContext context)
    {
        Sheet.Size(Cols, Rows);
        foreach (var dot in _dots)
        {
            Sheet.Put(dot.X, dot.Y, _fresh.Contains(dot) ? TabSigns.Noise : '#');
        }
        Sheet.Draw(context, default, _high, Tones);
    }
}
