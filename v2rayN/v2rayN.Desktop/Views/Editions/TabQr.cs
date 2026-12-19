using Avalonia.Layout;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>
/// The person's own subscription as a code for a phone. The link is personal, so the code is hidden in noise until it is
/// asked for, and hides again by itself. What it holds is V2pn's doing: the provider cannot put another address into it.
/// </summary>
internal sealed class TabQrBlock : TabBlock
{
    private static readonly TimeSpan Shown = TimeSpan.FromSeconds(60);

    private readonly TabQr _code;
    private readonly TabPush _push;
    private readonly DispatcherTimer _hide = new() { Interval = Shown };
    private bool _open;

    public TabQrBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _code = new TabQr(Fill);
        _push = Push(L.TabQrShow, Press);
        _push.View.Margin = new Thickness(0, 12, 0, 0);
        _hide.Tick += (_, _) => Open(null);
        _code.Away += () => Open(null);
        Child = Column(Top(spec.Title ?? L.TabQrTitle), _push.View, _code);
    }

    public override void Update(TabSnapshot s)
    {
        var there = s.State.Sub is not (V2pnTabSub.Guest or V2pnTabSub.LinkGone);
        _push.View.IsEnabled = there;
        _push.View.Opacity = there ? 1 : 0.5;
        if (!there && _open)
        {
            Open(null);
        }
    }

    private async void Press()
    {
        try
        {
            var code = _open ? null : await Board.Actions.QrAsync();
            // The screen may be gone by the time the code is made.
            if (code == null || TopLevel.GetTopLevel(this) != null)
            {
                Open(code);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("V2pn tab QR", ex);
        }
    }

    private void Open(bool[,]? code)
    {
        _open = code != null;
        _hide.Stop();
        if (_open)
        {
            _hide.Start();
        }
        _code.Show(code);
        _push.Label = _open ? L.TabQrHide : L.TabQrShow;
        Avalonia.Automation.AutomationProperties.SetName(_code, _open ? L.TabQrTitle : string.Empty);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Open(null);
        _code.Drop();
    }
}

/// <summary>Noise that gathers into a code. Hidden, only its three corners are there; whole, it is solid squares on white, or a phone would not read it.</summary>
internal sealed class TabQr : SignControl
{
    private const int Usual = 33;
    private const double Edge = 2;

    private static readonly IBrush White = Brushes.White;
    private static readonly IBrush Black = TabPaint.B(V2pnColor.Parse("#121211"));

    private bool[,]? _code;
    private bool[,]? _last;
    private double _share;

    public TabQr(TabFill fill)
        : base(fill)
    {
    }

    public void Show(bool[,]? code)
    {
        _last = code ?? _code;
        _code = code;
        if (!Motion.Enabled)
        {
            _share = code == null ? 0 : 1;
        }
        Renew();
    }

    /// <summary>Nobody sees it any more: the window is minimised or in the tray.</summary>
    public event Action? Away;

    /// <summary>Nothing is left of the code, without a fade: it must not be there when the screen comes back.</summary>
    public void Drop()
    {
        (_code, _last, _share) = (null, null, 0);
        Renew();
    }

    protected override void OnUnseen()
    {
        if (_code != null || _last != null)
        {
            Away?.Invoke();
            Drop();
        }
    }

    // The way to the code and back from it goes on in a window nobody works in too: hiding is not for beauty.
    protected override int Pace => (_code != null ? _share < 1 : _share > 0) ? 33 : _code == null && Active ? 420 : 0;

    protected override void Step()
    {
        _share = Math.Clamp(_share + (_code != null ? 0.045 : -0.07), 0, 1);
        if (_share <= 0)
        {
            _last = null;
        }
    }

    public override void Render(DrawingContext context)
    {
        var side = Math.Min(Bounds.Width, Bounds.Height);
        if (side < 40)
        {
            return;
        }
        var code = _code ?? _last;
        var n = code?.GetLength(0) ?? Usual;
        // Whole dots of the screen: a square of two and a half of them would blur.
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var m = Math.Max(1 / scale, Math.Floor(side / (n + (2 * Edge)) * scale) / scale);
        var whole = m * (n + (2 * Edge));
        var at = new Point(Math.Floor((Bounds.Width - whole) / 2 * scale) / scale, Math.Floor((Bounds.Height - whole) / 2 * scale) / scale);
        if (_share > 0)
        {
            using (context.PushOpacity(_share))
            {
                context.DrawRectangle(White, null, new RoundedRect(new Rect(at, new Size(whole, whole)), 10));
            }
        }
        Span<char> ink = stackalloc char[n];
        Span<char> faint = stackalloc char[n];
        for (var y = 0; y < n; y++)
        {
            for (var x = 0; x < n; x++)
            {
                (ink[x], faint[x]) = (' ', ' ');
                var corner = (x < 8 && y < 8) || (x > n - 9 && y < 8) || (x < 8 && y > n - 9);
                var dark = corner ? Corner(x < 8 ? x : n - 1 - x, y < 8 ? y : n - 1 - y) : code?[y, x] == true;
                if (_share > 0 && ((x * 73) + (y * 151)) % 89 / 89d < _share * 1.02)
                {
                    if (dark)
                    {
                        context.FillRectangle(Black, new Rect(at.X + ((x + Edge) * m), at.Y + ((y + Edge) * m), m, m));
                    }
                }
                else if (corner)
                {
                    ink[x] = dark ? '#' : ' ';
                }
                else if (Random.Shared.NextDouble() < 0.46)
                {
                    faint[x] = TabSigns.Noise;
                }
            }
            var row = new Point(at.X + (Edge * m), at.Y + ((y + Edge) * m));
            TabSigns.Draw(context, ink, row, m, _share > 0.5 ? Black : Tones[SignSheet.Ink], m);
            TabSigns.Draw(context, faint, row, m, Tones[_share > 0.5 ? SignSheet.Quiet : SignSheet.Faint], m);
        }
    }

    /// <summary>The square in a square every code has in three corners, counted from the corner.</summary>
    private static bool Corner(int x, int y) => x < 7 && y < 7 && (x is 0 or 6 || y is 0 or 6 || (x is >= 2 and <= 4 && y is >= 2 and <= 4));
}
