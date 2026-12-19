using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>What one tile is painted with: its ground, its ink, its accent and the shades between them.</summary>
internal sealed record TabFill(V2pnColor Ground, V2pnColor Ink, V2pnColor Accent, V2pnColor OnAccent, V2pnColor Muted, bool Bare = false)
{
    public V2pnColor Line => TabPaint.Mix(Ground, Ink, 0.13);

    /// <summary>A step off the ground, for fields and chips.</summary>
    public V2pnColor Soft => TabPaint.Mix(Ground, Ink, 0.07);

    public V2pnColor Step => TabPaint.Mix(Ground, Ink, 0.16);
}

/// <summary>
/// A tab's colours, type and shape, ready to draw with. The provider picks five colours; what stands on them is
/// worked out here, and text that would not read on its ground is moved in lightness until it does. The site's editor
/// shows a provider the same picture (site/src/app/tab): what changes in how a tab is drawn changes there too.
/// </summary>
internal sealed class TabPaint
{
    /// <param name="colors">The look's own, or those it has for the time the VPN is off.</param>
    public TabPaint(V2pnTabLook look, V2pnTabColors colors)
    {
        (Bg, Card, Accent, Extra) = (V2pnColor.Parse(colors.Bg), V2pnColor.Parse(colors.Card), V2pnColor.Parse(colors.Accent), V2pnColor.Parse(colors.Extra));
        Dark = Bg.Luminance < 0.2;
        var ink = V2pnColor.Parse(colors.Ink);
        Ink = V2pnThemePalette.Readable(ink, Card);
        // On the accent stands whichever of the provider's own darks and lights reads better there.
        V2pnColor On(V2pnColor ground) => V2pnThemePalette.Readable(Better(ground, Dark ? Bg : Ink, Dark ? Ink : Card), ground);
        OnAccent = On(Accent);
        OnExtra = On(Extra);
        Page = V2pnThemePalette.Readable(Better(Bg, Ink, Card), Bg);
        PageMuted = Muted(Page, Bg, 0.68);
        (Radius, Gap, Lines) = (look.Radius, look.Gap, look.Lines);
        Text = Family(look.Text);
        Head = Family(look.Head);
        _card = new TabFill(Card, Ink, Accent, OnAccent, Muted(Ink, Card, 0.64));
        var onInk = V2pnThemePalette.Readable(Card, ink);
        _ink = new TabFill(ink, onInk, Accent, OnAccent, Muted(onInk, ink, 0.64));
        _accent = new TabFill(Accent, OnAccent, OnAccent, Accent, Muted(OnAccent, Accent, 0.82));
        _extra = new TabFill(Extra, OnExtra, OnExtra, Extra, Muted(OnExtra, Extra, 0.82));
        _none = new TabFill(Bg, Page, Accent, OnAccent, PageMuted, Bare: true);
    }

    private readonly TabFill _card;
    private readonly TabFill _ink;
    private readonly TabFill _accent;
    private readonly TabFill _extra;
    private readonly TabFill _none;

    public V2pnColor Bg { get; }

    public V2pnColor Card { get; }

    public V2pnColor Ink { get; }

    public V2pnColor Accent { get; }

    public V2pnColor OnAccent { get; }

    public V2pnColor Extra { get; }

    public V2pnColor OnExtra { get; }

    /// <summary>Text straight on the background.</summary>
    public V2pnColor Page { get; }

    public V2pnColor PageMuted { get; }

    public bool Dark { get; }

    public double Radius { get; }

    public double Gap { get; }

    /// <summary>The cards have a hairline round them.</summary>
    public bool Lines { get; }

    public FontFamily Text { get; }

    public FontFamily Head { get; }

    public TabFill Fill(string tone) => tone switch
    {
        V2pnTabTones.Ink => _ink,
        V2pnTabTones.Accent => _accent,
        V2pnTabTones.Extra => _extra,
        V2pnTabTones.None => _none,
        _ => _card,
    };

    /// <summary>The tiles of "modes" take the four fills in turn.</summary>
    public TabFill Turn(int i) => (i % 4) switch { 0 => _accent, 1 => _ink, 2 => _extra, _ => _card };

    /// <summary>A corner that never turns a small thing into a pill unless the provider's corners are that round.</summary>
    public CornerRadius Corner(double most) => new(Math.Min(most, Radius));

    public static V2pnColor Mix(V2pnColor a, V2pnColor b, double k)
    {
        byte At(byte x, byte y) => (byte)Math.Round(x + ((y - x) * k));
        return new V2pnColor(At(a.R, b.R), At(a.G, b.G), At(a.B, b.B));
    }

    private static V2pnColor Better(V2pnColor ground, V2pnColor a, V2pnColor b) =>
        V2pnColor.Contrast(a, ground) >= V2pnColor.Contrast(b, ground) ? a : b;

    private static V2pnColor Muted(V2pnColor ink, V2pnColor ground, double k) => V2pnThemePalette.Readable(Mix(ground, ink, k), ground);

    private static FontFamily Family(string name) => new($"avares://V2pn/Assets/Fonts#{name}");

    public static IBrush B(V2pnColor c) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromRgb(c.R, c.G, c.B));

    public static IBrush B(V2pnColor c, double alpha) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromArgb((byte)Math.Round(alpha * 255), c.R, c.G, c.B));
}

/// <summary>V2pn's line icons for tabs: 24 by 24, drawn with a 2 px line in the colour of the text beside them.</summary>
internal sealed class TabIcon : Control
{
    private static readonly Dictionary<string, string> Paths = new(StringComparer.Ordinal)
    {
        ["home"] = "M3 11 12 3l9 8v9a1 1 0 0 1-1 1h-5v-7H9v7H4a1 1 0 0 1-1-1z",
        ["globe"] = "M2 12a10 10 0 1 0 20 0 10 10 0 1 0-20 0M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20M2 12h20",
        ["chart"] = "M4 20V10M10 20V4M16 20v-7M22 20H2",
        ["card"] = "M4 5h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2zM2 10h20M6 15h4",
        ["help"] = "M2 12a10 10 0 1 0 20 0 10 10 0 1 0-20 0M9.2 9a3 3 0 0 1 5.8 1c0 2-3 2.5-3 4M12 17.5v.01",
        ["users"] = "M5 8a4 4 0 1 0 8 0 4 4 0 1 0-8 0M2 20a7 7 0 0 1 14 0M17 5.5a3.5 3.5 0 0 1 0 6.5M19 14.5a7 7 0 0 1 3 5.5",
        ["game"] = "M8 6h8a6 6 0 0 1 0 12H8A6 6 0 0 1 8 6zM7 12h4M9 10v4M15.5 11v.01M18 13.5v.01",
        ["film"] = "M5 4h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM8 4v16M16 4v16M3 9h5M3 15h5M16 9h5M16 15h5",
        ["phone"] = "M5 4h4l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v4a1 1 0 0 1-1 1A16 16 0 0 1 4 5a1 1 0 0 1 1-1z",
        ["all"] = "M7 9a3 3 0 1 0 0 6c3 0 7-6 10-6a3 3 0 1 1 0 6c-3 0-7-6-10-6z",
        ["power"] = "M12 3v9M6.3 6.8a8 8 0 1 0 11.4 0",
        ["star"] = "M12 3l2.8 5.7 6.2.9-4.5 4.4 1.1 6.2L12 17.3 6.4 20.2 7.5 14 3 9.6l6.2-.9z",
        ["search"] = "M3.5 11a7.5 7.5 0 1 0 15 0 7.5 7.5 0 1 0-15 0M21 21l-4.3-4.3",
        ["pc"] = "M4 4h16a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM8 21h8M12 17v4",
        ["mob"] = "M8.500 2h7A2.500 2.500 0 0 1 18 4.500v15a2.500 2.500 0 0 1-2.500 2.500h-7A2.500 2.500 0 0 1 6 19.500v-15A2.500 2.500 0 0 1 8.500 2zM11 18h2",
        ["tv"] = "M4 6h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2zM8 2l4 4 4-4",
        ["chat"] = "M21 12a8.5 8.5 0 0 1-12.5 7.500L3 21l1.5-5A8.500 8.500 0 1 1 21 12z",
        ["mail"] = "M5 5h14a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2zM3 7l9 6 9-6",
        ["ok"] = "M4 12.5l5 5L20 6.5",
        ["right"] = "M5 12h14M13 6l6 6-6 6",
        ["down"] = "M6 9l6 6 6-6",
        ["bell"] = "M6 9a6 6 0 1 1 12 0c0 6 2.500 7 2.500 7h-17C3.500 16 6 15 6 9M10 20a2.200 2.200 0 0 0 4 0",
        ["gear"] = "M14 7a2 2 0 1 0 4 0 2 2 0 1 0-4 0M6 17a2 2 0 1 0 4 0 2 2 0 1 0-4 0M4 7h10M18 7h2M4 17h2M10 17h10",
        ["route"] = "M2.500 18a2.500 2.500 0 1 0 5 0 2.500 2.500 0 1 0-5 0M17.500 2.800a1.500 1.500 0 1 0 3 0 1.500 1.500 0 1 0-3 0M8 18h6a4 4 0 0 0 0-8h-4a4 4 0 0 1 0-8h6",
        ["text"] = "M5 6V4h14v2M12 4v16M9 20h6",
        ["image"] = "M5 4h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM7.500 9a1.500 1.500 0 1 0 3 0 1.500 1.500 0 1 0-3 0M4 17l5-5 4 4 3-3 4 4",
        ["hash"] = "M5 9h15M4 15h15M10 4 8 20M16 4l-2 16",
        ["pulse"] = "M2 12h5l3-8 4 16 3-8h5",
        ["list"] = "M8 6h13M8 12h13M8 18h13M3.5 6v.01M3.5 12v.01M3.5 18v.01",
        ["cross"] = "M6 6l12 12M18 6 6 18",
        ["stop"] = "M2 12a10 10 0 1 0 20 0 10 10 0 1 0-20 0M12 8v5M12 16.5v.01",
    };

    private static readonly Dictionary<string, Geometry> Parsed = new(StringComparer.Ordinal);

    private readonly Geometry _geometry;
    private readonly IBrush _brush;
    private readonly Pen _pen;
    private bool _filled;

    public TabIcon(string name, double size, V2pnColor color, double line = 2)
    {
        if (!Parsed.TryGetValue(name, out var geometry))
        {
            Parsed[name] = geometry = StreamGeometry.Parse(Paths.GetValueOrDefault(name, Paths["list"]));
        }
        _geometry = geometry;
        _brush = TabPaint.B(color);
        _pen = new Pen(_brush, line, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        Width = Height = size;
        VerticalAlignment = VerticalAlignment.Center;
        IsHitTestVisible = false;
    }

    /// <summary>A star that is on.</summary>
    public bool Filled
    {
        get => _filled;
        set
        {
            if (_filled != value)
            {
                _filled = value;
                InvalidateVisual();
            }
        }
    }

    public override void Render(DrawingContext context)
    {
        using (context.PushTransform(Matrix.CreateScale(Bounds.Width / 24, Bounds.Height / 24)))
        {
            context.DrawGeometry(_filled ? _brush : null, _pen, _geometry);
        }
    }
}

/// <summary>The small parts every block is made of.</summary>
internal static class TabParts
{
    public static readonly FontFeatureCollection Tabular = [FontFeature.Parse("tnum")];

    public static TextBlock Words(string? text, double size, V2pnColor color, FontFamily family, FontWeight weight = FontWeight.Normal, bool wrap = false) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        FontFamily = family,
        Foreground = TabPaint.B(color),
        TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>A button that is only its content: hover dims it (Scene.AddButtonStyles on the root), the keyboard gives it a ring.</summary>
    public static Button Press(Control content, Action run, string? name, double radius, V2pnColor ring)
    {
        var button = Scene.Button(content, null, "#000000", radius, new Thickness(0));
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.BorderThickness = new Thickness(0);
        content.HorizontalAlignment = HorizontalAlignment.Stretch;
        content.VerticalAlignment = VerticalAlignment.Stretch;
        button.FocusAdorner = new Avalonia.Controls.Templates.FuncTemplate<Control>(() => new Border
        {
            BorderBrush = TabPaint.B(ring),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(radius),
        });
        button.Click += (_, _) => run();
        if (name != null)
        {
            Avalonia.Automation.AutomationProperties.SetName(button, name);
        }
        return button;
    }

    /// <summary>A text box that is only its letters: the theme's own grounds and borders, which follow V2pn's colours, are off.</summary>
    public static void Plain(TextBox box, TabFill fill)
    {
        foreach (var key in new[]
                 {
                     "TextBoxDefaultBackground", "TextBoxDefaultBorderBrush", "TextBoxPointeroverBackground", "TextBoxPointeroverBorderBrush",
                     "TextBoxPressedBackground", "TextBoxPressedBorderBrush", "TextBoxFocusBorderBrush",
                 })
        {
            box.Resources[key] = Brushes.Transparent;
        }
        box.Resources["TextBoxPlaceholderForeground"] = TabPaint.B(fill.Muted);
        box.Resources["TextBoxSelectionBackground"] = TabPaint.B(fill.Accent, 0.35);
        box.FocusAdorner = null;
    }

    /// <summary>The country's flag in a small frame, or nothing for a country V2pn has no flag of.</summary>
    public static Control Flag(string? code, double width = 24)
    {
        var image = Converters.V2pnConverters.Flag(code);
        return new Border
        {
            Width = width,
            Height = Math.Round(width * 0.72),
            CornerRadius = new CornerRadius(width > 30 ? 5 : 3),
            ClipToBounds = true,
            IsVisible = image != null,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new Image { Source = image, Stretch = Stretch.UniformToFill },
        };
    }

    public static ScrollViewer Scroll(Control content) => new()
    {
        Content = content,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
    };
}

/// <summary>
/// The grid of a screen: 12 columns, tiles placed in their order into the first place they fit. A narrow window has 2
/// columns (a small tile takes one, the rest the whole width), V2pn's mini window has one.
/// </summary>
internal sealed class TabGrid : Panel
{
    private const double MinRow = 58;
    private const int Columns = V2pnTabReader.Columns;
    private double _gap;
    private double _viewport;
    private int _across = Columns;

    public double Gap
    {
        get => _gap;
        set
        {
            _gap = value;
            InvalidateMeasure();
        }
    }

    /// <summary>The height a screen may take without scrolling: 8 rows fill it.</summary>
    public double Viewport
    {
        get => _viewport;
        set
        {
            if (Math.Abs(_viewport - value) > 0.5)
            {
                _viewport = value;
                InvalidateMeasure();
            }
        }
    }

    /// <summary>Tiles side by side at most: <see cref="V2pnTabReader.Columns"/> as laid out by the provider, or 2, or 1.</summary>
    public int Across
    {
        get => _across;
        set
        {
            if (_across != value)
            {
                _across = value;
                InvalidateMeasure();
            }
        }
    }

    private double Row => _across < Columns ? 72 : Math.Max(MinRow, Math.Floor((_viewport - ((V2pnTabReader.MaxRows + 1) * _gap)) / V2pnTabReader.MaxRows * 100) / 100);

    /// <summary>
    /// Each tile's columns and rows. In a narrow window the small ones go in pairs, as tall as the taller of the two, and
    /// one left without a pair takes the whole width: no holes.
    /// </summary>
    private List<(TabBlock Block, int W, int H)> Sizes()
    {
        var tiles = Children.OfType<TabBlock>().Select(b => (Block: b, b.Spec.W, b.Spec.H)).ToList();
        if (_across == Columns)
        {
            return tiles;
        }
        // A drawing as tall as the whole window would push everything under it out of sight.
        int Tall(int i) => Math.Max(tiles[i].W >= 8 && tiles[i].H == 1 ? 1 : 2, tiles[i].Block.Spec.Kind == V2pnTabKinds.Ascii || tiles[i].Block.Spec.Look == "globe" ? Math.Min(4, tiles[i].H) : tiles[i].H);
        var sizes = tiles.Select((t, i) => (t.Block, W: Columns, H: Tall(i))).ToList();
        if (_across == 2)
        {
            var small = Enumerable.Range(0, tiles.Count).Where(i => tiles[i].W <= 4).ToList();
            for (var k = 0; k + 1 < small.Count; k += 2)
            {
                var tall = Math.Max(Tall(small[k]), Tall(small[k + 1]));
                sizes[small[k]] = (tiles[small[k]].Block, Columns / 2, tall);
                sizes[small[k + 1]] = (tiles[small[k + 1]].Block, Columns / 2, tall);
            }
        }
        return sizes;
    }

    private List<(TabBlock Block, int X, int Y, int W, int H)> Place()
    {
        var taken = new List<bool[]>();
        var placed = new List<(TabBlock, int, int, int, int)>();
        foreach (var (block, w, h) in Sizes())
        {
            for (var y = 0; ; y++)
            {
                while (taken.Count < y + h)
                {
                    taken.Add(new bool[Columns]);
                }
                var x = Enumerable.Range(0, Columns - w + 1).FirstOrDefault(
                    x => Enumerable.Range(y, h).All(r => Enumerable.Range(x, w).All(c => !taken[r][c])), -1);
                if (x < 0)
                {
                    continue;
                }
                for (var r = y; r < y + h; r++)
                {
                    Array.Fill(taken[r], true, x, w);
                }
                placed.Add((block, x, y, w, h));
                break;
            }
        }
        return placed;
    }

    private Rect Box(double width, int x, int y, int w, int h)
    {
        var column = (width - ((Columns + 1) * _gap)) / Columns;
        return new Rect(_gap + (x * (column + _gap)), _gap + (y * (Row + _gap)), Math.Max(0, (w * column) + ((w - 1) * _gap)), (h * Row) + ((h - 1) * _gap));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 1000 : availableSize.Width;
        double bottom = 0;
        foreach (var (block, x, y, w, h) in Place())
        {
            var box = Box(width, x, y, w, h);
            block.Measure(box.Size);
            bottom = Math.Max(bottom, box.Bottom);
        }
        return new Size(width, bottom + _gap);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var (block, x, y, w, h) in Place())
        {
            block.Arrange(Box(finalSize.Width, x, y, w, h));
        }
        return finalSize;
    }
}
