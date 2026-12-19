using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Media.TextFormatting;
using Avalonia.Rendering;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

// What everything drawn with characters in a provider's tab stands on: the sheet of cells, the clock of what moves, the
// drawings V2pn has of its own. The site's editor draws the same (site/src/app/tab/signs.js).

/// <summary>The family, the shape of its cell and the colour of a light.</summary>
internal static class TabSigns
{
    /// <summary>Every character of Geist Mono is 0.6 as wide as it is high.</summary>
    public const double Wide = 0.6;

    private const string Any = "#/\\|-_+*:.<>=%&";

    /// <summary>Characters lower than this are drawn a step heavier: thin ones fade into a pale ground.</summary>
    private const double Small = 10;

    private static readonly Lazy<(GlyphTypeface Face, ushort[] Glyphs, double Base)> Large = new(() => Read(FontWeight.Normal));
    private static readonly Lazy<(GlyphTypeface Face, ushort[] Glyphs, double Base)> Fine = new(() => Read(FontWeight.Medium));

    private static (GlyphTypeface Face, ushort[] Glyphs, double Base) Read(FontWeight weight)
    {
        var face = new Typeface(new FontFamily("avares://V2pn/Assets/Fonts#Geist Mono"), FontStyle.Normal, weight).GlyphTypeface;
        var glyphs = new ushort[128];
        for (var c = ' '; c <= '~'; c++)
        {
            glyphs[c] = face.CharacterToGlyphMap[c];
        }
        var m = face.Metrics;
        // The line of the family stands in the middle of the cell; up is negative.
        var (up, down) = ((double)m.Ascent / m.DesignEmHeight, (double)m.Descent / m.DesignEmHeight);
        return (face, glyphs, ((1 - (down - up)) / 2) - up);
    }

    /// <summary>A sign with no meaning, for what is being deciphered.</summary>
    public static char Noise => Any[Random.Shared.Next(Any.Length)];

    /// <summary>The accent as a light on this ground: on a pale one a shade deeper, or thin characters would fade into it.</summary>
    public static V2pnColor Lamp(TabFill fill) => fill.Ground.Luminance > 0.4 ? TabPaint.Mix(fill.Accent, V2pnColor.Parse("#000000"), 0.13) : fill.Accent;

    /// <summary>The brushes of the tones of a sheet (<see cref="SignSheet"/>) on this tile.</summary>
    public static IBrush[] Tones(TabFill fill) =>
        [TabPaint.B(fill.Ink), TabPaint.B(Lamp(fill)), TabPaint.B(TabPaint.Mix(fill.Ground, fill.Ink, 0.52)), TabPaint.B(TabPaint.Mix(fill.Ground, fill.Ink, 0.28))];

    /// <summary>Draws characters in cells of their own, so that none drifts from its place.</summary>
    /// <param name="step">How wide a cell is, where it is not as wide as a character.</param>
    public static void Draw(DrawingContext context, ReadOnlySpan<char> line, Point at, double high, IBrush brush, double? step = null)
    {
        if (line.IsWhiteSpace())
        {
            return;
        }
        var left = step is { } cell ? (cell - (high * Wide)) / 2 : 0;
        var (face, glyphs, down) = (high < Small ? Fine : Large).Value;
        var infos = new GlyphInfo[line.Length];
        for (var i = 0; i < line.Length; i++)
        {
            infos[i] = new GlyphInfo(glyphs[line[i] is >= ' ' and <= '~' ? line[i] : '?'], i, step ?? (high * Wide));
        }
        using var run = new GlyphRun(face, high, new string(line).AsMemory(), infos, new Point(at.X + left, at.Y + (high * down)));
        context.DrawGlyphRun(brush, run);
    }
}

/// <summary>A sheet of cells, each with a character and one of four tones: ink, lamp, quiet, faint.</summary>
internal sealed class SignSheet
{
    public const byte Ink = 0;
    public const byte Lamp = 1;
    public const byte Quiet = 2;
    public const byte Faint = 3;

    private char[] _signs = [];
    private byte[] _tones = [];

    public int Cols { get; private set; }

    public int Rows { get; private set; }

    public void Size(int cols, int rows)
    {
        (cols, rows) = (Math.Clamp(cols, 0, 1000), Math.Clamp(rows, 0, 1000));
        if (cols != Cols || rows != Rows)
        {
            (Cols, Rows) = (cols, rows);
            (_signs, _tones) = (new char[cols * rows], new byte[cols * rows]);
        }
        Array.Fill(_signs, ' ');
    }

    public char this[int x, int y] => x >= 0 && y >= 0 && x < Cols && y < Rows ? _signs[(y * Cols) + x] : ' ';

    public void Put(int x, int y, char sign, byte tone = Ink)
    {
        if (x >= 0 && y >= 0 && x < Cols && y < Rows)
        {
            (_signs[(y * Cols) + x], _tones[(y * Cols) + x]) = (sign, tone);
        }
    }

    public void CopyTo(SignSheet other)
    {
        other.Size(Cols, Rows);
        _signs.CopyTo(other._signs, 0);
        _tones.CopyTo(other._tones, 0);
    }

    /// <summary>Paints the sheet with its first cell at <paramref name="at"/>, in cells <paramref name="high"/> tall.</summary>
    public void Draw(DrawingContext context, Point at, double high, IReadOnlyList<IBrush> tones)
    {
        Span<char> line = stackalloc char[Cols];
        for (var y = 0; y < Rows; y++)
        {
            for (byte tone = 0; tone < tones.Count; tone++)
            {
                var (first, last) = (-1, -1);
                for (var x = 0; x < Cols; x++)
                {
                    var i = (y * Cols) + x;
                    line[x] = ' ';
                    if (_signs[i] != ' ' && _tones[i] == tone)
                    {
                        line[x] = _signs[i];
                        first = first < 0 ? x : first;
                        last = x;
                    }
                }
                if (first >= 0)
                {
                    TabSigns.Draw(context, line[first..(last + 1)], new Point(at.X + (first * high * TabSigns.Wide), at.Y + (y * high)), high, tones[tone]);
                }
            }
        }
    }
}

/// <summary>
/// Something drawn with characters that may move. Its clock runs only while it has something to move and somebody can
/// see it; <see cref="Wake"/> starts it again, and the tab's update once a second calls that.
/// </summary>
internal abstract class SignControl : Control, ICustomHitTest
{
    private readonly DispatcherTimer _clock = new();

    protected SignControl(TabFill fill)
    {
        Tones = TabSigns.Tones(fill);
        ClipToBounds = true;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
        _clock.Tick += (_, _) =>
        {
            if (!Seen)
            {
                _clock.Stop();
                return;
            }
            Step();
            InvalidateVisual();
            Wake();
        };
    }

    protected IBrush[] Tones { get; }

    protected SignSheet Sheet { get; } = new();

    protected static double Seconds => Environment.TickCount64 / 1000d;

    /// <summary>Milliseconds to the next picture; 0 while nothing moves.</summary>
    protected abstract int Pace { get; }

    /// <summary>Moves everything on by one picture.</summary>
    protected virtual void Step()
    {
    }

    /// <summary>The window was minimised or went to the tray.</summary>
    protected virtual void OnUnseen()
    {
    }

    /// <summary>How long what moves for beauty alone goes on after the person last touched the window.</summary>
    private const double Patience = 60;

    private double _touched = Seconds;

    /// <summary>The person works in this window now: what moves for beauty alone rests without them, or it would eat the battery.</summary>
    protected bool Active => _window != null && (_window.IsActive || OffscreenMode.IsOn) && Seconds - _touched < Patience;

    /// <summary>Something happened worth watching.</summary>
    protected void Stir() => _touched = Seconds;

    private bool Seen => IsEffectivelyVisible && TopLevel.GetTopLevel(this) is Window { WindowState: not WindowState.Minimized };

    protected void Wake()
    {
        var pace = Motion.Enabled && Seen ? Pace : 0;
        if (pace <= 0)
        {
            _clock.Stop();
            return;
        }
        var wait = TimeSpan.FromMilliseconds(pace);
        if (_clock.Interval != wait)
        {
            _clock.Interval = wait;
        }
        if (!_clock.IsEnabled)
        {
            _clock.Start();
        }
    }

    /// <summary>Something changed: painted now, and the clock looked at again.</summary>
    protected void Renew()
    {
        InvalidateVisual();
        Wake();
    }

    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is Window window)
        {
            _window = window;
            window.PropertyChanged += Window_PropertyChanged;
            window.AddHandler(PointerMovedEvent, Window_Touched, RoutingStrategies.Tunnel, true);
            window.AddHandler(KeyDownEvent, Window_Touched, RoutingStrategies.Tunnel, true);
        }
        Stir();
        Wake();
    }

    private Window? _window;

    /// <summary>What stopped while the window was away goes on when it is back.</summary>
    private void Window_PropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowBase.IsActiveProperty || e.Property == Window.WindowStateProperty || e.Property == IsVisibleProperty)
        {
            if (_window is not { IsVisible: true, WindowState: not WindowState.Minimized })
            {
                OnUnseen();
            }
            Window_Touched(sender, null);
        }
    }

    private void Window_Touched(object? sender, RoutedEventArgs? e)
    {
        Stir();
        if (!_clock.IsEnabled)
        {
            Wake();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_window != null)
        {
            _window.PropertyChanged -= Window_PropertyChanged;
            _window.RemoveHandler(PointerMovedEvent, Window_Touched);
            _window.RemoveHandler(KeyDownEvent, Window_Touched);
        }
        _window = null;
        _clock.Stop();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Renew();
    }
}

/// <summary>Assets/Tab/signs.json: the switch in every position of its handle, the stations of the check, and which character is like what (tools/signs).</summary>
internal sealed class TabSignArt
{
    public sealed record Frame([property: JsonPropertyName("art")] string Art, [property: JsonPropertyName("knob")] int[][] Knob);

    public sealed record LeverArt([property: JsonPropertyName("cols")] int Cols, [property: JsonPropertyName("rows")] int Rows,
        [property: JsonPropertyName("frames")] Frame[] Frames, [property: JsonPropertyName("lamps")] int[][][] Lamps);

    public sealed record Station([property: JsonPropertyName("cols")] int Cols, [property: JsonPropertyName("rows")] int Rows,
        [property: JsonPropertyName("art")] string Art, [property: JsonPropertyName("lit")] int[][] Lit);

    private sealed record Data([property: JsonPropertyName("signs")] string Signs, [property: JsonPropertyName("across")] int Across, [property: JsonPropertyName("down")] int Down,
        [property: JsonPropertyName("dark")] string Dark, [property: JsonPropertyName("coast")] string Coast, [property: JsonPropertyName("lever")] LeverArt Lever, [property: JsonPropertyName("chain")] Station[] Chain);

    private static readonly Lazy<TabSignArt> Loaded = new(() =>
    {
        using var stream = AssetLoader.Open(new Uri("avares://V2pn/Assets/Tab/signs.json"));
        return new TabSignArt(JsonSerializer.Deserialize<Data>(stream)!);
    });

    private readonly string _byTone;

    private TabSignArt(Data data)
    {
        (Coast, Lever, Chain) = (data.Coast, data.Lever, data.Chain);
        var places = data.Across * data.Down;
        _byTone = new string([.. data.Signs.Select((c, i) => (c, Tone: data.Dark.Substring(i * places, places).Sum(d => Convert.ToInt32(d.ToString(), 16)))).OrderBy(s => s.Tone).Select(s => s.c)]);
    }

    public static TabSignArt Instance => Loaded.Value;

    /// <summary>The character for a cell some of whose 2 by 4 parts are covered; bit 0 is the top left one.</summary>
    public string Coast { get; }

    public LeverArt Lever { get; }

    public Station[] Chain { get; }

    /// <summary>The character <paramref name="steps"/> darker than <paramref name="sign"/>.</summary>
    public char Darker(char sign, int steps)
    {
        var i = _byTone.IndexOf(sign, StringComparison.Ordinal);
        return _byTone[Math.Clamp((i < 0 ? _byTone.Length / 2 : i) + steps, 0, _byTone.Length - 1)];
    }
}

/// <summary>Words that change as if a cipher were being broken (tab.look.cipher): signs first, then the letters, from left to right.</summary>
internal static class TabCipher
{
    private const int Signs = 6;

    private sealed class Work
    {
        public string Text = string.Empty;
        public DispatcherTimer? Clock;
    }

    private static readonly ConditionalWeakTable<TextBlock, Work> Works = [];

    /// <summary>Words were put there before.</summary>
    public static bool Knows(TextBlock block) => Works.TryGetValue(block, out _);

    public static void Set(TextBlock block, string? words, bool cipher)
    {
        var text = words ?? string.Empty;
        var work = Works.GetOrCreateValue(block);
        if (work.Text == text && (work.Clock != null || block.Text == words))
        {
            return;
        }
        var was = block.Text ?? string.Empty;
        work.Clock?.Stop();
        (work.Text, work.Clock) = (text, null);
        // What is being read aloud is the word, not the signs on the way to it.
        Avalonia.Automation.AutomationProperties.SetName(block, text);
        if (!cipher || !Motion.Enabled || was.Length == 0 || text.Length == 0 || !block.IsEffectivelyVisible)
        {
            block.Text = words;
            return;
        }
        var most = Math.Max(was.Length, text.Length);
        var pace = Math.Min(1, 16d / most);
        var step = 0;
        var clock = work.Clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(34) };
        clock.Tick += (_, _) =>
        {
            step++;
            if (step > (most * pace) + Signs)
            {
                clock.Stop();
                work.Clock = null;
                block.Text = text;
                return;
            }
            block.Text = At(was, text, step, pace);
        };
        clock.Start();
    }

    private static string At(string was, string text, int step, double pace)
    {
        var line = new StringBuilder();
        for (var i = 0; i < Math.Max(was.Length, text.Length); i++)
        {
            var at = step - (i * pace);
            var after = i < text.Length ? text[i] : '\0';
            var sign = at < 0 ? (i < was.Length ? was[i] : '\0')
                : at >= Signs ? after
                : after == ' ' ? ' '
                : after != '\0' || at < Signs / 2 ? TabSigns.Noise : '\0';
            if (sign != '\0')
            {
                line.Append(sign);
            }
        }
        return line.ToString();
    }
}
