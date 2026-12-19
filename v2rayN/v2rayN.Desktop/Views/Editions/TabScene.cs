using Avalonia.Layout;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>
/// A provider's own tab (partner.json "tab"): its screens, its menu, its colours. V2pn draws every part of it and keeps
/// three things for itself: the line over the screens that says what is wrong, what the main button does when connecting
/// cannot help (V2pnTabRules), and the sign-in while there is no subscription of the provider's.
/// </summary>
public sealed class TabScene : EditionScene
{
    /// <summary>Below this the side menu is only its icons and a screen has two columns.</summary>
    private const double Slim = 800;

    /// <summary>...and below this one.</summary>
    private const double Mini = 520;

    // The lines the person put away, with the day: a reminder is back tomorrow, not on the next start of V2pn.
    private static readonly Dictionary<string, DateTime> Hidden = new(StringComparer.Ordinal);

    private readonly TabBoard _board;
    private readonly ITabActions _actions;
    private readonly V2pnTab _tab;
    // Everything from here to the pages is made again when the light goes on or off.
    private DockPanel _frame = null!;
    private Border _nav = null!;
    private Border _strip = null!;
    private ScrollViewer _screen = null!;
    private ContentControl _guest = null!;
    private readonly Dictionary<string, TabGrid> _pages = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Page, string Block), object> _kept = [];
    private readonly TabLight _light = new();
    private readonly Panel _whole;
    private readonly List<(string Page, Border Ground, Control[] Parts, TextBlock Name, Border? Under)> _links = [];
    private string _page;
    private string _navMode = string.Empty;
    private TextBlock? _topName;
    private bool _isGuest;
    private object? _stripShown;

    public TabScene(V2pnPartner partner, V2pnTab tab, IEditionActions actions, ITabActions tabActions)
        : base(partner, actions)
    {
        (_tab, _actions) = (tab, tabActions);
        _board = new TabBoard(partner, tab, tabActions, Open);
        _board.Leaving = Leave;
        _page = tab.Pages[0].Id;
        FontFamily = _paint.Text;
        FontSize = 14;
        _whole = new Panel { Children = { _light } };
        Content = _whole;
        Compose();
        // Unseen until the first snapshot: "disconnected, no data" for a moment would be a lie.
        _frame.Opacity = 0;
    }

    private TabPaint _paint => _board.Paint;

    /// <summary>The tab's ground has changed with the light.</summary>
    public Action? Relit { get; init; }

    /// <summary>The whole of the tab in the colours of now.</summary>
    private void Compose()
    {
        Foreground = TabPaint.B(_paint.Page);
        Background = TabPaint.B(_paint.Bg);
        Styles.Clear();
        Scene.AddButtonStyles(this, _paint.Page.Hex);
        _frame = new DockPanel { Background = TabPaint.B(_paint.Bg) };
        (_nav, _strip) = (new Border(), new Border { IsVisible = false });
        _guest = new ContentControl { IsVisible = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        (_navMode, _stripShown, _isGuest) = (string.Empty, null, false);
        _pages.Clear();
        _screen = TabParts.Scroll(new Panel());
        _screen.PropertyChanged += (_, e) =>
        {
            if (e.Property == BoundsProperty)
            {
                SizePages();
            }
        };
        var main = new DockPanel { Children = { _strip, new Panel { Children = { _screen, _guest } } } };
        DockPanel.SetDock(_strip, Dock.Top);
        _frame.Children.Add(_nav);
        _frame.Children.Add(main);
        _whole.Children.Insert(0, _frame);
        BuildNav(_tab.Nav == "left" && Bounds.Width is > 0 and < Slim ? "rail" : _tab.Nav);
        ShowPage(enter: false);
    }

    /// <summary>
    /// The VPN went on or off and the provider has other colours for it: the tab is made anew in them, and the light
    /// spreads over the old one from the switch.
    /// </summary>
    private void Relight(bool lit)
    {
        _light.End();
        foreach (var (page, grid) in _pages)
        {
            foreach (var block in grid.Children.OfType<TabBlock>())
            {
                if (block.Kept is { } kept)
                {
                    _kept[(page, block.Spec.Id)] = kept;
                }
            }
        }
        var (old, seen, at) = (_frame, _frame.Opacity > 0 && IsEffectivelyVisible && Common.Motion.Enabled, _screen.Offset);
        var from = LightFrom();
        _board.Lit = lit;
        Compose();
        _screen.Offset = at;
        if (seen)
        {
            old.IsHitTestVisible = false;
            // The old tab lies over the new one and gives way to it.
            _light.Shine(old, from, _paint.Fill(V2pnTabTones.None), () => _whole.Children.Remove(old));
        }
        else
        {
            _frame.Opacity = old.Opacity;
            _whole.Children.Remove(old);
        }
        Relit?.Invoke();
    }

    private Point LightFrom()
    {
        var blocks = _pages.TryGetValue(_page, out var grid) ? grid.Children.OfType<TabBlock>().ToList() : [];
        if (blocks.OfType<TabLeverBlock>().Select(b => b.Light(this)).FirstOrDefault(p => p != null) is { } knob)
        {
            return knob;
        }
        var main = blocks.FirstOrDefault(b => b.Spec.Kind == V2pnTabKinds.Connect);
        return main?.TranslatePoint(new Point(main.Bounds.Width / 2, main.Bounds.Height / 2), this) ?? new Point(Bounds.Width / 2, 0);
    }

    /// <summary>Opens the provider's chat; a drawing of this screen that can fly goes first.</summary>
    private void Leave(Action open)
    {
        var flies = _pages.TryGetValue(_page, out var grid) ? grid.Children.OfType<TabAsciiBlock>().FirstOrDefault(b => b.Flies != null) : null;
        if (flies?.Flies is not { } art || !Common.Motion.Enabled)
        {
            open();
            return;
        }
        _light.Fly(art, _paint.Fill(V2pnTabTones.None));
        DispatcherTimer.RunOnce(open, TimeSpan.FromMilliseconds(700));
    }

    /// <summary>The tab's own ground is dark: the title bar, menus and dialogs follow it.</summary>
    public bool IsDark => _paint.Dark;

    /// <summary>The screen on now, so that a rebuilt tab opens on it.</summary>
    public string Page => _page;

    public void Open(string page)
    {
        if (page == _page || _isGuest || !_tab.Pages.Any(p => p.Id == page))
        {
            return;
        }
        _page = page;
        ShowPage(enter: true);
        PaintNav();
    }

    /// <summary>The tab is shown again after another one was: the graphs start anew, the minutes between are not known.</summary>
    public void Again() => _board.Forget();

    public override void Update(EditionSnapshot s)
    {
        // The tab has a snapshot of its own.
    }

    public void Update(TabSnapshot s)
    {
        _board.Take(s);
        // While a connection comes up the light stays as it was: it is on only when the VPN really works.
        if (_tab.Look.Off != null && (s.Phase != TabPhase.Wait || _board.Instead != null) && (_board.Works && _board.Instead == null) is var lit && lit != _board.Lit)
        {
            Relight(lit);
        }
        // Asked for (the old link is dead), the sign-in goes once there is a subscription that works.
        _asked &= s.State.Sub is V2pnTabSub.LinkGone or V2pnTabSub.Guest;
        ShowStrip(s);
        ShowGuest(_asked || s.State.Sub == V2pnTabSub.Guest, s);
        if (_pages.TryGetValue(_page, out var grid) && !_isGuest)
        {
            foreach (var block in grid.Children.OfType<TabBlock>())
            {
                block.Update(s);
            }
        }
        if (_frame.Opacity == 0)
        {
            _ = Common.Motion.Enter(_frame, dy: 0, ms: 160);
        }
    }

    private bool _asked;

    /// <summary>The sign-in over the screens, with a way back: the subscription there is stays until a new one is added.</summary>
    public void AskSignIn()
    {
        _asked = true;
        ShowStrip(_board.Now);
        ShowGuest(true, _board.Now);
    }

    private void ShowGuest(bool guest, TabSnapshot s)
    {
        if (guest != _isGuest || (guest && _guest.Content == null))
        {
            _isGuest = guest;
            _guest.Content = guest ? SignIn() : null;
            _guest.IsVisible = guest;
            _screen.IsVisible = !guest;
            // Nothing to walk through before there is a subscription; a menu at the foot would be an empty bar.
            foreach (var link in _links)
            {
                link.Ground.IsVisible = !guest;
            }
            _nav.IsVisible = !guest || _tab.Nav != "bottom";
            if (!guest && _pages.TryGetValue(_page, out var grid))
            {
                foreach (var block in grid.Children.OfType<TabBlock>())
                {
                    block.Update(s);
                }
            }
        }
    }

    // ---- screens ----

    private void ShowPage(bool enter)
    {
        if (!_pages.TryGetValue(_page, out var grid))
        {
            grid = new TabGrid { Gap = _paint.Gap };
            foreach (var spec in _tab.Pages.First(p => p.Id == _page).Blocks)
            {
                try
                {
                    var block = Block(spec);
                    grid.Children.Add(block);
                    if (_kept.Remove((_page, spec.Id), out var kept))
                    {
                        _remind.Add((block, kept));
                    }
                }
                catch (Exception ex)
                {
                    // One block that does not build costs the screen that block, not the tab.
                    Logging.SaveLog($"V2pn tab {Partner.Id}, block {spec.Id} ({spec.Kind})", ex);
                }
            }
            _pages[_page] = grid;
        }
        foreach (var block in grid.Children.OfType<TabBlock>())
        {
            block.Update(_board.Now);
        }
        foreach (var (block, kept) in _remind)
        {
            block.Kept = kept;
        }
        _remind.Clear();
        SizePages();
        _screen.Content = grid;
        _screen.Offset = default;
        if (enter)
        {
            _ = Common.Motion.Enter(grid, dy: 4, ms: 180);
        }
    }

    private readonly List<(TabBlock Block, object Kept)> _remind = [];

    private TabBlock Block(V2pnTabBlock spec) => spec.Kind switch
    {
        V2pnTabKinds.Connect when spec.Look == "lever" => new TabLeverBlock(_board, spec),
        V2pnTabKinds.Connect => new TabConnectBlock(_board, spec),
        V2pnTabKinds.Servers => new TabServersBlock(_board, spec),
        V2pnTabKinds.Map when spec.Look == "globe" => new TabGlobeBlock(_board, spec),
        V2pnTabKinds.Map => new TabMapBlock(_board, spec),
        V2pnTabKinds.Route => new TabRouteBlock(_board, spec),
        V2pnTabKinds.Speed when spec.Look == "board-ascii" => new TabBoardBlock(_board, spec),
        V2pnTabKinds.Speed => new TabSpeedBlock(_board, spec),
        V2pnTabKinds.Stat => new TabStatBlock(_board, spec),
        V2pnTabKinds.Usage => new TabUsageBlock(_board, spec),
        V2pnTabKinds.Plan => new TabPlanBlock(_board, spec),
        V2pnTabKinds.Tariffs => new TabTariffsBlock(_board, spec),
        V2pnTabKinds.Devices => new TabDevicesBlock(_board, spec),
        V2pnTabKinds.Modes => new TabModesBlock(_board, spec),
        V2pnTabKinds.News => new TabNewsBlock(_board, spec),
        V2pnTabKinds.Diag => new TabDiagBlock(_board, spec),
        V2pnTabKinds.Help => new TabHelpBlock(_board, spec),
        V2pnTabKinds.Faq => new TabFaqBlock(_board, spec),
        V2pnTabKinds.Options => new TabOptionsBlock(_board, spec),
        V2pnTabKinds.Text => new TabTextBlock(_board, spec),
        V2pnTabKinds.Button => new TabTapBlock(_board, spec),
        V2pnTabKinds.Picture => new TabPictureBlock(_board, spec),
        V2pnTabKinds.Ascii => new TabAsciiBlock(_board, spec),
        V2pnTabKinds.Qr => new TabQrBlock(_board, spec),
        _ => throw new NotSupportedException(spec.Kind),
    };

    private void SizePages()
    {
        foreach (var grid in _pages.Values)
        {
            grid.Viewport = _screen.Bounds.Height;
            grid.Across = Bounds.Width <= 0 || Bounds.Width >= Slim ? V2pnTabReader.Columns : Bounds.Width >= Mini ? 2 : 1;
        }
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        BuildNav(_tab.Nav == "left" && e.NewSize.Width < Slim ? "rail" : _tab.Nav);
        PaintNav();
        SizePages();
        ShowStrip(_board.Now);
    }

    // ---- menu ----

    private void BuildNav(string mode)
    {
        if (mode == _navMode)
        {
            return;
        }
        _navMode = mode;
        _links.Clear();
        var side = mode is "left" or "rail";
        DockPanel.SetDock(_nav, mode switch { "top" => Dock.Top, "bottom" => Dock.Bottom, _ => Dock.Left });
        (_nav.Width, _nav.Height) = mode switch { "left" => (196d, double.NaN), "rail" => (64, double.NaN), "top" => (double.NaN, 58), _ => (double.NaN, 76) };
        _nav.BorderBrush = TabPaint.B(TabPaint.Mix(_paint.Bg, _paint.Page, 0.12));
        _nav.BorderThickness = new Thickness(0, 0, 0, mode == "top" ? 1 : 0);

        var links = new StackPanel { Orientation = side ? Orientation.Vertical : Orientation.Horizontal, Spacing = 2 };
        foreach (var page in _tab.Pages)
        {
            links.Children.Add(Link(page, mode));
        }
        Avalonia.Automation.AutomationProperties.SetName(links, L.TabScreens);
        var mark = Scene.Mark(Partner, _paint.Accent.Hex, _paint.OnAccent.Hex, 28);
        if (mark is Border square)
        {
            square.CornerRadius = _paint.Corner(9);
        }
        var name = TabParts.Words(Partner.Name, mode == "top" ? 20 : 17, _paint.Page, _paint.Head, FontWeight.SemiBold);
        switch (mode)
        {
            case "bottom":
                _nav.Child = new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Padding = new Thickness(6),
                    CornerRadius = new CornerRadius(34),
                    Background = TabPaint.B(_paint.Card),
                    Child = links,
                };
                break;
            case "top":
                name.Margin = new Thickness(10, 0, 0, 0);
                _topName = name;
                ToolTip.SetTip(mark, Partner.Name);
                var gap = new Border { Width = 26 };
                var row = new DockPanel { Margin = new Thickness(18, 0), Children = { mark, name, gap, new ScrollViewer { Content = links, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled } } };
                _nav.Child = row;
                break;
            case "rail":
                mark.HorizontalAlignment = HorizontalAlignment.Center;
                links.HorizontalAlignment = HorizontalAlignment.Center;
                ToolTip.SetTip(mark, Partner.Name);
                _nav.Child = new StackPanel { Margin = new Thickness(8, 20, 0, 14), Spacing = 20, Children = { mark, links } };
                break;
            default:
                var brand = new Grid { Margin = new Thickness(10, 0, 0, 0), ColumnDefinitions = new("Auto,*"), ColumnSpacing = 10, Children = { mark, name } };
                Grid.SetColumn(name, 1);
                _nav.Child = new StackPanel { Margin = new Thickness(12, 20, 0, 14), Spacing = 20, Children = { brand, links } };
                break;
        }
        if (_isGuest)
        {
            foreach (var link in _links)
            {
                link.Ground.IsVisible = false;
            }
        }
        PaintNav();
    }

    private Button Link(V2pnTabPage page, string mode)
    {
        // Both of the icon's colours are drawn and one is shown: a line icon takes its colour when it is made.
        var (idle, lit) = LinkColours(mode);
        var icons = new Panel { Children = { new TabIcon(page.Icon, 20, idle), new TabIcon(page.Icon, 20, lit) } };
        var name = TabParts.Words(page.Name, mode == "top" ? 15 : 14, idle, _paint.Text, FontWeight.Medium);
        name.IsVisible = mode != "rail";
        icons.IsVisible = mode != "top";
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 11, Children = { icons, name }, VerticalAlignment = VerticalAlignment.Center };
        Border? under = null;
        Control inside = row;
        if (mode == "top")
        {
            under = new Border { Height = 3, VerticalAlignment = VerticalAlignment.Bottom, Background = TabPaint.B(_paint.Accent) };
            inside = new Panel { Children = { row, under } };
        }
        var ground = new Border
        {
            Height = mode switch { "top" => 57, "bottom" => 48, _ => 38 },
            Padding = new Thickness(mode switch { "rail" => 9, "top" => 14, "bottom" => 18, _ => 12 }, 0),
            CornerRadius = mode switch { "top" => default, "bottom" => new CornerRadius(28), _ => _paint.Corner(12) },
            Child = inside,
        };
        var press = TabParts.Press(ground, () => Open(page.Id), page.Name, ground.CornerRadius.TopLeft, _paint.Page);
        if (mode == "rail")
        {
            ToolTip.SetTip(press, page.Name);
            ToolTip.SetPlacement(press, PlacementMode.Right);
        }
        _links.Add((page.Id, ground, [icons.Children[0], icons.Children[1]], name, under));
        return press;
    }

    private (V2pnColor Idle, V2pnColor Lit) LinkColours(string mode) => mode switch
    {
        "bottom" => (_paint.Fill(V2pnTabTones.Card).Muted, _paint.Card),
        "top" => (_paint.PageMuted, _paint.Page),
        _ => (_paint.PageMuted, _paint.Ink),
    };

    private void PaintNav()
    {
        var (idle, lit) = LinkColours(_navMode);
        // In V2pn's smallest window the screens matter more than the name, which is in the title bar too.
        _topName?.IsVisible = Bounds.Width <= 0 || Bounds.Width >= Mini;
        foreach (var (page, ground, parts, name, under) in _links)
        {
            var on = page == _page;
            ground.Background = on && _navMode != "top" ? TabPaint.B(_navMode == "bottom" ? _paint.Ink : _paint.Card) : Brushes.Transparent;
            (parts[0].IsVisible, parts[1].IsVisible) = (!on, on);
            name.Foreground = TabPaint.B(on ? lit : idle);
            if (_navMode == "bottom")
            {
                name.IsVisible = Bounds.Width >= 640 || (on && Bounds.Width >= 430);
            }
            if (under != null)
            {
                under.IsVisible = on;
            }
        }
    }

    // ---- V2pn's line over the screens ----

    private static (string Ground, string Ink) Tone(V2pnTabTone tone) => tone switch
    {
        V2pnTabTone.Ok => ("#7FDDA6", "#04180D"),
        V2pnTabTone.Warn => ("#F3C35B", "#1B1406"),
        V2pnTabTone.Stop => ("#FF8C8C", "#200506"),
        _ => ("#CBD6F7", "#0C1330"),
    };

    private string HideKey(V2pnTabSays says) => $"{Partner.Id}/{says}";

    /// <summary>The line to show: the most important one the person has not put away today.</summary>
    private V2pnTabNotice? Notice(V2pnTabState state)
    {
        while (V2pnTabRules.Notice(state) is { } notice)
        {
            if (!Hidden.TryGetValue(HideKey(notice.Says), out var day) || day != DateTime.Today)
            {
                return notice;
            }
            // What the person put away for today is taken out, and the next thing to say, if any, takes its place.
            var rest = notice.Says switch
            {
                V2pnTabSays.EndsSoon => state with { Days = null },
                V2pnTabSays.LowTraffic => state with { Left = null },
                V2pnTabSays.Stale => state with { Stale = false },
                V2pnTabSays.LocalOnly => state with { LocalOnly = false },
                V2pnTabSays.NeedsNewer => state with { NeedsNewer = false },
                _ => null,
            };
            if (rest == null)
            {
                return notice;
            }
            state = rest;
        }
        return null;
    }

    private void ShowStrip(TabSnapshot s)
    {
        // On the sign-in the line about the dead link would send here again.
        var notice = _asked ? null : Notice(s.State);
        if (notice == null)
        {
            _stripShown = null;
            _strip.IsVisible = false;
            return;
        }
        var (title, text) = TabSay.Notice(notice.Says, s, Partner.Name);
        var words = _tab.Words;
        string? Label(V2pnTabDo? what) => what is { } w ? TabSay.Small(w, s, words, notice.Says) : null;
        var busy = s.Checking || notice.Says == V2pnTabSays.WaitingForPayment;
        // The fix of a problem is V2pn's own button: while its header has none to offer, the line has none either.
        var main = notice.Main == V2pnTabDo.AppFix && s.ProblemFix == null ? null : notice.Main;
        var stacked = Bounds.Width is > 0 and < 640;
        // In a small window the line leaves the screens their room: the explanation stays only where something is broken.
        var hint = stacked && notice.Tone != V2pnTabTone.Stop ? text : null;
        text = hint == null ? text : null;
        var under = stacked && (main != null && notice.More != null || text.IsNotEmpty());
        var shown = (notice.Says, notice.Tone, title, text, Label(main), Label(notice.More), busy, stacked);
        if (Equals(shown, _stripShown))
        {
            return;
        }
        var isNew = _stripShown is not ValueTuple<V2pnTabSays, V2pnTabTone, string, string?, string?, string?, bool, ValueTuple<bool>> was || was.Item1 != notice.Says;
        _stripShown = shown;

        var (ground, ink) = Tone(notice.Tone);
        var inkColour = V2pnColor.Parse(ink);
        Control icon = busy
            ? new Avalonia.Controls.Shapes.Path { Classes = { "spinner" }, Width = 18, Height = 18, Margin = new Thickness(2), Stroke = TabPaint.B(inkColour), StrokeThickness = 2.4 }
            : new TabIcon(notice.Tone == V2pnTabTone.Ok ? "ok" : notice.Tone == V2pnTabTone.Info ? "bell" : "stop", 22, inkColour);
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { TabParts.Words(title, 15, inkColour, _paint.Text, FontWeight.SemiBold, wrap: true) } };
        if (text.IsNotEmpty())
        {
            lines.Children.Add(TabParts.Words(text, 14, inkColour, _paint.Text, wrap: true));
        }
        var buttons = new WrapPanel { ItemSpacing = 4, LineSpacing = 6, VerticalAlignment = VerticalAlignment.Center, ItemsAlignment = WrapPanelItemsAlignment.End };
        void Add(V2pnTabDo? what, bool strong)
        {
            if (what is not { } w)
            {
                return;
            }
            var label = TabSay.Small(w, s, words, notice.Says);
            var dark = strong ? V2pnColor.Parse("#17181C") : V2pnColor.Parse(ground);
            var box = new Border
            {
                Height = 38,
                Padding = new Thickness(strong ? 18 : 14, 0),
                CornerRadius = _paint.Corner(19),
                Background = TabPaint.B(dark),
                Child = TabParts.Words(label, 14, strong ? V2pnColor.White : inkColour, _paint.Text, strong ? FontWeight.SemiBold : FontWeight.Medium),
            };
            buttons.Children.Add(TabParts.Press(box, () => Do(w, notice.Says), label, box.CornerRadius.TopLeft, inkColour));
        }
        Add(notice.More, false);
        Add(main, true);
        Grid.SetColumn(lines, 1);
        Grid.SetColumn(buttons, under ? 0 : 2);
        Grid.SetColumnSpan(buttons, under ? 2 : 1);
        Grid.SetRow(buttons, under ? 1 : 0);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        _strip.Child = new Grid { ColumnDefinitions = new(under ? "Auto,*" : "Auto,*,Auto"), RowDefinitions = new(under ? "Auto,Auto" : "Auto"), ColumnSpacing = 14, RowSpacing = under ? 8 : 0, Children = { icon, lines, buttons } };
        _strip.Background = TabPaint.B(V2pnColor.Parse(ground));
        _strip.CornerRadius = _paint.Corner(18);
        _strip.Margin = new Thickness(_navMode == "left" || _navMode == "rail" ? _paint.Gap : Math.Max(_paint.Gap, 8), Math.Max(_paint.Gap, 8), Math.Max(_paint.Gap, 8), 0);
        _strip.Padding = new Thickness(16, 11, 11, 11);
        _strip.IsVisible = true;
        ToolTip.SetTip(_strip, hint);
        Avalonia.Automation.AutomationProperties.SetName(_strip, (text ?? hint).IsNullOrEmpty() ? title : $"{title}. {text ?? hint}");
        Avalonia.Automation.AutomationProperties.SetLiveSetting(_strip, Avalonia.Automation.AutomationLiveSetting.Polite);
        if (isNew && IsEffectivelyVisible)
        {
            _ = Common.Motion.Enter(_strip, dy: -8, ms: 220);
        }
    }

    private void Do(V2pnTabDo what, V2pnTabSays says)
    {
        if (what == V2pnTabDo.Hide && says != V2pnTabSays.PaymentArrived)
        {
            Hidden[HideKey(says)] = DateTime.Today;
            ShowStrip(_board.Now);
            return;
        }
        _actions.Do(what);
    }

    // ---- signing in ----

    private ScrollViewer SignIn()
    {
        var f = _paint.Fill(V2pnTabTones.Card);
        TextBlock Say(string text, bool muted = false) => TabParts.Words(text, 14, muted ? f.Muted : f.Ink, _paint.Text, wrap: true);
        TabPush Push(string label, Action run, bool strong)
        {
            var push = new TabPush(_paint, label, run, 44, 14, f.Ink);
            push.Fill(strong ? f.Accent : f.Step, strong ? f.OnAccent : f.Ink);
            push.View.HorizontalAlignment = HorizontalAlignment.Left;
            return push;
        }
        Border Part(string title, string text, params Control[] more)
        {
            var stack = new StackPanel { Spacing = 10, Children = { TabParts.Words(title, 17, f.Ink, _paint.Head, FontWeight.SemiBold, wrap: true), Say(text, muted: true) } };
            stack.Children.AddRange(more);
            return new Border { Background = TabPaint.B(f.Ground), CornerRadius = new CornerRadius(_paint.Radius), Padding = new Thickness(22), Child = stack };
        }
        var parts = new List<Border>();
        if (_actions.OffersCode)
        {
            parts.Add(Part(L.TabByCode, L.TabByCodeText, Push(L.TabGetCode, _actions.SignInByCode, true).View));
        }

        var problem = TabParts.Words(null, 14, V2pnThemePalette.Readable(V2pnColor.Parse("#C22B2B"), f.Ground), _paint.Text, FontWeight.Medium, wrap: true);
        problem.IsVisible = false;
        var link = new TextBox { PlaceholderText = "https://", FontFamily = _paint.Text, FontSize = 14, MinHeight = 0, Padding = new Thickness(14, 0), BorderThickness = default, VerticalContentAlignment = VerticalAlignment.Center, Foreground = TabPaint.B(f.Ink), CaretBrush = TabPaint.B(f.Ink), Background = Brushes.Transparent };
        TabParts.Plain(link, f);
        Avalonia.Automation.AutomationProperties.SetName(link, L.TabLinkLabel);
        var field = new Border { Height = 44, CornerRadius = _paint.Corner(22), Background = TabPaint.B(f.Soft), Child = link };
        link.GotFocus += (_, _) => field.BoxShadow = BoxShadows.Parse($"0 0 0 2 {f.Accent.Hex}");
        link.LostFocus += (_, _) => field.BoxShadow = default;
        link.VerticalAlignment = VerticalAlignment.Center;
        var busy = false;
        async void AddLink()
        {
            if (busy)
            {
                return;
            }
            busy = true;
            problem.IsVisible = false;
            try
            {
                var why = link.Text?.Trim() is { Length: > 0 } url ? await _actions.SignInByLinkAsync(url) : L.TabLinkEmpty;
                problem.Text = why;
                problem.IsVisible = why != null;
            }
            catch (Exception ex)
            {
                Logging.SaveLog("V2pn tab sign-in", ex);
                problem.Text = L.LoginAddFailed;
                problem.IsVisible = true;
            }
            finally
            {
                busy = false;
            }
        }
        link.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                AddLink();
            }
        };
        parts.Add(Part(L.TabByLink, L.TabByLinkText, field, problem, Push(L.AddServer, AddLink, !_actions.OffersCode).View));

        var links = _tab.Links;
        if (links.Pay != null || links.Cabinet != null)
        {
            parts.Add(Part(L.TabNoSub, links.Pay != null ? L.TabNoSubText : L.TabNoSubSite, Push(links.Pay != null ? L.TabChoosePlan : L.TabOpenSite, () => _actions.Do(links.Pay != null ? V2pnTabDo.Pay : V2pnTabDo.Cabinet), false).View));
        }

        var cards = new TabColumns { Gap = Math.Max(8, _paint.Gap), Least = 270 };
        cards.Children.AddRange(parts);
        var title = TabParts.Words(string.Format(L.TabWelcome, Partner.Name), 32, _paint.Page, _paint.Head, FontWeight.SemiBold, wrap: true);
        title.Margin = new Thickness(0, 0, 0, 22);
        var all = new StackPanel { Margin = new Thickness(20), MaxWidth = 980, VerticalAlignment = VerticalAlignment.Center, Children = { title, cards } };
        if (_asked)
        {
            var back = new TabPush(_paint, L.TabBack, () =>
            {
                _asked = false;
                ShowStrip(_board.Now);
                ShowGuest(false, _board.Now);
            }, 44, 14, _paint.Page);
            back.Fill(TabPaint.Mix(_paint.Bg, _paint.Page, 0.12), _paint.Page);
            back.View.HorizontalAlignment = HorizontalAlignment.Left;
            back.View.Margin = new Thickness(0, 18, 0, 0);
            all.Children.Add(back.View);
        }
        return TabParts.Scroll(all);
    }
}

/// <summary>Equal columns of one height side by side, or one under another where they would be narrow.</summary>
internal sealed class TabColumns : Panel
{
    public double Gap { get; init; }

    public double Least { get; init; }

    private int Count(double width) => Math.Clamp((int)((width + Gap) / (Least + Gap)), 1, Math.Max(1, Children.Count));

    private double Place(double width, bool arrange)
    {
        var count = Count(width);
        double y = 0;
        for (var i = 0; i < Children.Count; i += count)
        {
            var row = Children.Skip(i).Take(count).ToList();
            // The last row fills the width when it is short of columns.
            var wide = (width - ((row.Count - 1) * Gap)) / row.Count;
            if (!arrange)
            {
                foreach (var child in row)
                {
                    child.Measure(new Size(wide, double.PositiveInfinity));
                }
            }
            var height = row.Max(c => c.DesiredSize.Height);
            if (arrange)
            {
                foreach (var (child, k) in row.Select((c, k) => (c, k)))
                {
                    child.Arrange(new Rect(k * (wide + Gap), y, wide, height));
                }
            }
            y += height + Gap;
        }
        return Math.Max(0, y - Gap);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 900 : availableSize.Width;
        return new Size(width, Place(width, arrange: false));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Place(finalSize.Width, arrange: true);
        return finalSize;
    }
}
