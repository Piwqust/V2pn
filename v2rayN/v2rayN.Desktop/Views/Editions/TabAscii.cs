using Avalonia.Media.TextFormatting;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>
/// A drawing of the provider's made of characters: whole in a tile of any shape, in the tile's ink. Its lamps light up
/// in the accent as the connection comes up, one step after another, and go out with it.
/// </summary>
internal sealed class TabAsciiBlock : TabBlock
{
    private readonly TabAscii _art;

    public TabAsciiBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _art = new TabAscii(spec.Art, spec.Lit, Fill) { Margin = Around };
        Child = _art;
    }

    public override void Update(TabSnapshot s) =>
        _art.Show(Spec.Look == "always" || Board.Works ? TabPhase.On : s.Phase == TabPhase.Wait && Board.Instead == null ? TabPhase.Wait : TabPhase.Off);
}

/// <summary>What the drawing and the graph of characters share: the family, the shape of its cell and drawing a line of them.</summary>
internal static class TabSigns
{
    /// <summary>Every character of Geist Mono is 0.6 as wide as it is high.</summary>
    public const double Wide = 0.6;

    private static readonly Typeface Face = new(new FontFamily("avares://V2pn/Assets/Fonts#Geist Mono"));
    private static readonly Typeface Strong = new(Face.FontFamily, FontStyle.Normal, FontWeight.Medium);

    // The family joins "--" and "//" into signs of their own, which would move the rest of the line.
    private static readonly FontFeatureCollection Apart = [FontFeature.Parse("liga=0"), FontFeature.Parse("calt=0"), FontFeature.Parse("dlig=0")];

    /// <summary>Draws <paramref name="line"/> with its first cell at <paramref name="at"/>, in cells <paramref name="high"/> tall.</summary>
    public static void Draw(DrawingContext context, string line, Point at, double high, IBrush brush, bool strong = false)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }
        using var text = new TextLayout(line, strong ? Strong : Face, high, brush, fontFeatures: Apart);
        text.Draw(context, new Point(at.X, at.Y + ((high - text.Height) / 2)));
    }

    /// <summary>The accent as a light on this ground: on a pale one a shade deeper, or thin characters would fade into it.</summary>
    public static V2pnColor Lamp(TabFill fill) => fill.Ground.Luminance > 0.4 ? TabPaint.Mix(fill.Accent, V2pnColor.Parse("#000000"), 0.13) : fill.Accent;
}

/// <summary>The drawing itself: a still picture that is painted again only while something of it changes.</summary>
internal sealed class TabAscii : Control
{
    private const int Steps = 12;
    private const double Largest = 22;

    /// <summary>Coarse to fine: the drawing comes into focus when its screen opens.</summary>
    private static readonly int[] Grains = [5, 4, 3, 2, 1];

    private readonly string[] _lines;
    private readonly int _cols;
    private readonly (int X, int Y)[] _lamps;
    private readonly IBrush _ink;
    private readonly IBrush _lamp;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMilliseconds(90) };
    private int _focus = Grains.Length - 1;
    private TabPhase? _phase;
    private int _from;
    private int _to;

    public TabAscii(IReadOnlyList<string> art, IReadOnlyList<string> lit, TabFill fill)
    {
        _lines = [.. art];
        _cols = Math.Max(1, _lines.Select(l => l.Length).DefaultIfEmpty(1).Max());
        // A row of things lights up from left to right, anything else from the top.
        var lamps = lit.SelectMany((l, y) => l.Select((c, x) => (c, x, y))).Where(v => v.c == '1' && v.y < _lines.Length && v.x < _lines[v.y].Length && _lines[v.y][v.x] != ' ').Select(v => (X: v.x, Y: v.y));
        _lamps = [.. _cols * TabSigns.Wide > _lines.Length * 2 ? lamps.OrderBy(v => v.X).ThenBy(v => v.Y) : lamps.OrderBy(v => v.Y).ThenBy(v => v.X)];
        (_ink, _lamp) = (TabPaint.B(fill.Ink), TabPaint.B(TabSigns.Lamp(fill)));
        ClipToBounds = true;
        IsHitTestVisible = false;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
        _clock.Tick += (_, _) => Step();
    }

    public void Show(TabPhase phase)
    {
        if (_phase == phase)
        {
            if (!_clock.IsEnabled)
            {
                Wake();
            }
            return;
        }
        var first = _phase == null;
        _phase = phase;
        if (phase == TabPhase.Off || first || !Common.Motion.Enabled)
        {
            // What is on already when the screen opens is simply on.
            (_from, _to) = (0, phase == TabPhase.On ? _lamps.Length : phase == TabPhase.Wait ? _lamps.Length / 2 : 0);
        }
        else if (phase == TabPhase.On)
        {
            _from = 0;
        }
        Wake();
        InvalidateVisual();
    }

    private void Wake()
    {
        if (Common.Motion.Enabled && IsEffectivelyVisible && Moves())
        {
            _clock.Start();
        }
        else
        {
            _clock.Stop();
        }
    }

    private bool Moves() => _focus < Grains.Length - 1 || (_lamps.Length > 0 && (_phase == TabPhase.Wait || (_phase == TabPhase.On && _to < _lamps.Length)));

    private void Step()
    {
        if (_focus < Grains.Length - 1)
        {
            _focus++;
        }
        else if (_lamps.Length > 0)
        {
            var step = Math.Max(1, (_lamps.Length + Steps - 1) / Steps);
            if (_phase == TabPhase.On)
            {
                _to = Math.Min(_lamps.Length, _to + step);
            }
            else if (_phase == TabPhase.Wait)
            {
                // A third of the lamps runs through all of them, again and again.
                var run = Math.Max(step, _lamps.Length / 3);
                _to = _to >= _lamps.Length + run ? step : _to + step;
                _from = Math.Max(0, _to - run);
            }
        }
        Wake();
        InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Common.Motion.Enabled && _lines.Length >= 12)
        {
            _focus = 0;
        }
        Wake();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _clock.Stop();
        _focus = Grains.Length - 1;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        if (_lines.Length == 0 || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }
        var every = Grains[_focus];
        var (cols, rows) = ((_cols + every - 1) / every, (_lines.Length + every - 1) / every);
        var high = Math.Min(Math.Min(Bounds.Width / (_cols * TabSigns.Wide), Bounds.Height / _lines.Length), Largest) * every;
        var left = (Bounds.Width - (_cols * high / every * TabSigns.Wide)) / 2;
        var top = (Bounds.Height - (_lines.Length * high / every)) / 2;
        var lit = new HashSet<(int, int)>();
        for (var i = Math.Max(0, _from); i < Math.Min(_to, _lamps.Length); i++)
        {
            lit.Add((_lamps[i].X / every, _lamps[i].Y / every));
        }
        var (dark, bright) = (new char[cols], new char[cols]);
        for (var y = 0; y < rows; y++)
        {
            for (var x = 0; x < cols; x++)
            {
                var sign = every == 1 ? At(x, y) : Coarse(x * every, y * every, every);
                var on = lit.Contains((x, y));
                (dark[x], bright[x]) = on ? (' ', sign) : (sign, ' ');
            }
            var at = new Point(left, top + (y * high));
            TabSigns.Draw(context, new string(dark), at, high, _ink);
            TabSigns.Draw(context, new string(bright), at, high, _lamp, strong: true);
        }
    }

    private char At(int x, int y) => y < _lines.Length && x < _lines[y].Length ? _lines[y][x] : ' ';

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
internal sealed class TabSignChart : Control
{
    private const double High = 12;

    private readonly IBrush _line;
    private readonly IBrush _under;
    private readonly IBrush _quiet;
    private double[] _data = [];
    private bool _on;
    private double _least;

    public TabSignChart(TabFill fill)
    {
        (_line, _under, _quiet) = (TabPaint.B(fill.Ink), TabPaint.B(TabSigns.Lamp(fill)), TabPaint.B(TabPaint.Mix(fill.Ground, fill.Ink, 0.35)));
        ClipToBounds = true;
        IsHitTestVisible = false;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
    }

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
        var start = Array.FindIndex(_data, v => !double.IsNaN(v));
        var (cols, rows) = ((int)(Bounds.Width / (High * TabSigns.Wide)), (int)(Bounds.Height / High));
        if (start < 0 || _data.Length - start < 2 || cols < 4 || rows < 2)
        {
            return;
        }
        var first = (int)Math.Ceiling(start * (cols - 1.0) / (_data.Length - 1));
        var top = Math.Max(_least, _data.Skip(start).Max()) * 1.15;
        var levels = new double[cols];
        for (var x = first; x < cols; x++)
        {
            var at = x * (_data.Length - 1.0) / (cols - 1);
            var i = Math.Clamp((int)at, start, _data.Length - 2);
            levels[x] = (_data[i] + ((_data[i + 1] - _data[i]) * Math.Clamp(at - i, 0, 1))) / top * (rows - 0.01);
        }
        var (line, under) = (Enumerable.Range(0, rows).Select(_ => Empty(cols)).ToArray(), Enumerable.Range(0, rows).Select(_ => Empty(cols)).ToArray());
        for (var x = first; x < cols; x++)
        {
            var (level, next) = (levels[x], levels[Math.Min(cols - 1, x + 1)]);
            var (low, high) = ((int)level, (int)next);
            for (var y = 0; y < low; y++)
            {
                under[rows - 1 - y][x] = '#';
            }
            line[rows - 1 - low][x] = high > low ? '/' : high < low ? '\\' : level - low < 0.5 ? '_' : '-';
            // A cliff: the line goes straight up or down between the two columns.
            for (var y = Math.Min(low, high) + 1; y < Math.Max(low, high); y++)
            {
                (line[rows - 1 - y][x], under[rows - 1 - y][x]) = ('|', ' ');
            }
        }
        var left = (Bounds.Width - (cols * High * TabSigns.Wide)) / 2;
        for (var y = 0; y < rows; y++)
        {
            var at = new Point(left, Bounds.Height - ((rows - y) * High));
            TabSigns.Draw(context, new string(under[y]), at, High, _on ? _under : _quiet);
            TabSigns.Draw(context, new string(line[y]), at, High, _on ? _line : _quiet);
        }
    }

    private static char[] Empty(int cols)
    {
        var line = new char[cols];
        Array.Fill(line, ' ');
        return line;
    }
}
