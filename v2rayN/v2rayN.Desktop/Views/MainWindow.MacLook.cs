using Avalonia.Automation;
using Avalonia.Controls.Chrome;
using v2rayN.Desktop.Common;
using HAlign = Avalonia.Layout.HorizontalAlignment;

namespace v2rayN.Desktop.Views;

/// <summary>
/// The main window as a Mac app lays its own out (Common/MacLook.cs): the list runs the window's full height with the
/// window buttons on it, the map fills the rest to the edges, and the title row is a toolbar floating over both. The
/// connection's state stands in the middle of it, so the header under it is the server and Connect alone. The list
/// can be put away (the button beside the window buttons, View → Hide Sidebar, ⌃⌘S) and slides as it does.
/// The places between the buttons belong to what lies under the toolbar: the strips there move the window.
/// </summary>
public partial class MainWindow
{
    // The longest state a toolbar has to hold, "Local proxy on port 20808" in capitals, and a little air.
    private const double MacPillRoom = 310;
    // Appearance, the mini window and the menu, with the gaps between them and after them.
    private const double MacToolsWidth = 120;

    private bool _macSliding;
    // Where the toolbar's name starts, counted from the map's left edge.
    private double _macLead;

    private bool MacSidebarHidden => MacLook.On && _config.UiItem.V2pnSidebarHidden;

    private double MacToolbar => _tier == BodyTier.Stacked ? MacLook.MiniToolbar : MacLook.Toolbar;

    // A partner's own screen or the walkthrough is over the list and the map: there is no list to put away.
    private bool MacCovered => editionHost.IsVisible || onboardingHost.IsVisible;

    private bool MacSidebarRight => Appearance.Current.SidebarSide == "right";

    // What never changes after the window is built.
    private void InitMacLook()
    {
        if (!MacLook.On)
        {
            return;
        }
        foreach (var layer in new Control[] { gridBody, onboardingHost })
        {
            Grid.SetRow(layer, 0);
            Grid.SetRowSpan(layer, 2);
        }
        gridBody.Margin = default;
        gridTitle.Background = null;
        borderStage.BorderThickness = default;
        stripStage.IsVisible = true;

        // The menu stands last, after the buttons a person uses more; the menu bar has everything in it as well.
        Grid.SetColumn(btnAppMenu, 6);
        btnAppMenu.Margin = new Thickness(0, 0, 12, 0);
        btnAppMenu.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        if (btnAppMenu.Content is PathIcon icon)
        {
            icon.Bind(PathIcon.DataProperty, icon.GetResourceObservable("SemiIconMore"));
        }
        if (btnAppMenu.Flyout is MenuFlyout menu)
        {
            menu.Placement = PlacementMode.BottomEdgeAlignedRight;
        }
        conTheme.Margin = btnMini.Margin = new Thickness(0, 0, 4, 0);

        btnSidebar.Click += (_, _) => ToggleMacSidebar();

        // A page (the log, the table) puts its own title where the window's name is.
        gridPageBar.Background = Brushes.Transparent;
        WindowDecorationProperties.SetElementRole(gridPageBar, WindowDecorationsElementRole.TitleBar);
        WindowDecorationProperties.SetElementRole(btnPageBack, WindowDecorationsElementRole.User);
        btnPageBack.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        pageOverlay.GetObservable(IsVisibleProperty).Subscribe(open => borderBrand.Opacity = open ? 0 : 1);

        // A partner's own screen and the walkthrough cover the list and the map; the toolbar then moves the window itself.
        editionHost.Padding = new Thickness(0, MacLook.Toolbar, 0, 0);
        editionHost.Bind(BackgroundProperty, this.GetResourceObservable("V2WindowBackground"));
        void Cover()
        {
            gridTitle.Background = MacCovered ? Brushes.Transparent : null;
            btnSidebar.IsVisible = !MacCovered && _tier != BodyTier.Stacked;
            PlaceMacTitle();
        }
        editionHost.GetObservable(IsVisibleProperty).Subscribe(_ => Cover());
        onboardingHost.GetObservable(IsVisibleProperty).Subscribe(_ => Cover());

        // What stands at the start of the toolbar comes and goes (a partner's tabs, the update badge).
        foreach (var part in new Control[] { borderBrand, borderTabs, btnNewUpdate })
        {
            part.SizeChanged += (_, _) => PlaceMacTitle();
            part.GetObservable(IsVisibleProperty).Subscribe(_ => Dispatcher.UIThread.Post(PlaceMacTitle, DispatcherPriority.Loaded));
        }
        gridBody.SizeChanged += (_, _) => ArrangeMacHeader();
    }

    /// <summary>The part of ApplyLayout that is a Mac's own; runs after the common part has set the columns.</summary>
    private void ArrangeMac()
    {
        if (!MacLook.On)
        {
            return;
        }
        var stacked = _tier == BodyTier.Stacked;
        gridRoot.RowDefinitions[0].Height = new GridLength(MacToolbar);
        ExtendClientAreaTitleBarHeightHint = MacToolbar;
        stripStage.Height = stripSidebar.Height = gridPageBar.Height = MacToolbar;
        stripSidebar.IsVisible = !stacked;
        btnSidebar.IsVisible = !stacked && !MacCovered;
        borderSidebar.BorderThickness = stacked ? new Thickness(0, 1, 0, 0)
            : MacSidebarRight ? new Thickness(1, 0, 0, 0) : new Thickness(0, 0, 1, 0);
        if (!stacked)
        {
            borderSidebar.IsVisible = !MacSidebarHidden;
        }
        scrollWelcome.Margin = stacked ? new Thickness(12, MacLook.MiniToolbar + 8, 12, 12) : new Thickness(0, MacLook.Toolbar, 0, 12);
        cardWelcome.Padding = new Thickness(26, 24, 26, 22);
        btnWelcomeImport.Height = btnWelcomePaste.Height = 40;

        var hint = MacSidebarHidden ? L.MacShowSidebar : L.MacHideSidebar;
        ToolTip.SetTip(btnSidebar, $"{hint}  ⌃⌘S");
        AutomationProperties.SetName(btnSidebar, hint);
        PlaceMacTitle();
    }

    private void TightenMac(bool stacked)
    {
        panelHeader.Spacing = panelHeadline.Spacing = stacked ? 5 : 6;
        borderHeaderFlag.Width = stacked ? 30 : 36;
        borderHeaderFlag.Height = stacked ? 22.5 : 27;
        borderHeaderFlag.CornerRadius = new CornerRadius(5);
        borderHeaderFlag.Margin = new Thickness(0, 0, stacked ? 10 : 12, 0);
        panelConnect.Margin = new Thickness(0, stacked ? 8 : 14, 0, 0);
        panelConnect.Spacing = stacked ? 8 : 10;
        btnConnect.Height = stacked ? 42 : 46;
        btnConnect.MinWidth = 260;
        btnConnect.CornerRadius = new CornerRadius(stacked ? 21 : 23);
        gridBar.RowSpacing = 4;
        gridSearch.Margin = new Thickness(12, stacked ? 12 : 0, 12, 10);
    }

    private void PlaceMacTitle() => PlaceMacTitle(MacSidebarHidden || MacCovered ? 0 : 1);

    /// <summary>
    /// Puts the toolbar's parts over what they belong to. <paramref name="shown"/> is how much of the list is out, from
    /// 0 to 1, so that they travel with its edge while it slides.
    /// </summary>
    private void PlaceMacTitle(double shown)
    {
        if (!MacLook.On || !_laidOut)
        {
            return;
        }
        // In full screen macOS takes the window buttons away.
        var buttons = OperatingSystem.IsMacOS() && WindowState != WindowState.FullScreen ? MacLook.WindowButtons : 12;
        var stacked = _tier == BodyTier.Stacked;
        var list = stacked ? 0 : SidebarPixelsShown(CurrentWidth()) * shown;
        var right = MacSidebarRight;
        double first;
        var last = 0d;
        if (stacked)
        {
            first = buttons;
            _macLead = buttons;
        }
        else if (right)
        {
            // The list's button stays at the window's right edge, over the list or past the map's own buttons.
            first = buttons;
            last = Math.Max(list, 42);
            _macLead = buttons;
        }
        else
        {
            // Over the list its button stands at the far end; with the list away, beside the window buttons.
            first = Math.Max(list, MacCovered ? buttons : buttons + 42);
            _macLead = first - list;
        }
        gridTitle.ColumnDefinitions[0].Width = new GridLength(first);
        gridTitle.ColumnDefinitions[8].Width = new GridLength(last);
        Grid.SetColumn(btnSidebar, right ? 8 : 0);

        var gap = shown > 0.5 && !right && !stacked ? 12 : 0;
        borderBrand.Margin = new Thickness(gap, 0, 0, 0);
        borderTabs.Margin = new Thickness(gap, 0, 0, 0);
        _macLead += gap;
        gridPageBar.Margin = new Thickness(_macLead + (borderTabs.IsVisible ? borderTabs.Bounds.Width + 8 : 0), 0, MacToolsWidth, 0);
        ArrangeMacHeader();
    }

    // The state stands in the middle of the toolbar when there is room between the name and the buttons, else under it.
    private void ArrangeMacHeader()
    {
        if (!MacLook.On || !_laidOut || _macSliding)
        {
            return;
        }
        if (_tier == BodyTier.Stacked)
        {
            panelHeader.Margin = new Thickness(14, MacLook.MiniToolbar + 2, 14, 0);
            pillState.Margin = default;
            return;
        }
        var stage = CurrentWidth() - SidebarPixels();
        var name = new Control[] { borderBrand, borderTabs, btnNewUpdate }.Where(c => c.IsVisible).Sum(c => c.Bounds.Width + 12);
        var tools = MacToolsWidth + (MacSidebarRight && MacSidebarHidden ? 42 : 0);
        var free = stage - (2 * Math.Max(_macLead + name, tools));
        var onBar = free >= MacPillRoom;
        panelHeader.Margin = new Thickness(16, onBar ? 13 : MacLook.Toolbar + 2, 16, 0);
        pillState.Margin = new Thickness(0, 0, 0, onBar ? 20 : 8);
    }

    /// <summary>Puts the list away or brings it back; it slides, and the map takes or gives the room with it.</summary>
    private void ToggleMacSidebar()
    {
        if (!MacLook.On || _tier == BodyTier.Stacked || _macSliding || MacCovered)
        {
            return;
        }
        var hide = !MacSidebarHidden;
        var full = SidebarPixelsShown(CurrentWidth());
        _config.UiItem.V2pnSidebarHidden = hide;
        _ = ConfigTextHandler.SaveConfig();
        if (!hide && WindowState == WindowState.Normal && CurrentWidth() < full + TwoColumnStageMin)
        {
            // Too narrow for both: the window grows, as Mail's and Finder's do, rather than fold into one column.
            Width = full + TwoColumnStageMin + 8;
        }
        if (!Motion.Enabled || GetTopLevel(this) is not { } top)
        {
            ApplyLayout();
            return;
        }
        var right = MacSidebarRight;
        var column = gridBody.ColumnDefinitions[right ? 1 : 0];
        borderSidebar.IsVisible = true;
        // Its own width all the way, held by its inner edge: it slides out of sight instead of being squeezed.
        borderSidebar.Width = full;
        borderSidebar.HorizontalAlignment = right ? HAlign.Left : HAlign.Right;
        _macSliding = true;
        TimeSpan? start = null;
        void Frame(TimeSpan now)
        {
            start ??= now;
            var t = Math.Clamp((now - start.Value).TotalMilliseconds / 260, 0, 1);
            var shown = hide ? 1 - Motion.Out.Ease(t) : Motion.Out.Ease(t);
            column.Width = new GridLength(full * shown);
            PlaceMacTitle(shown);
            if (t < 1)
            {
                top.RequestAnimationFrame(Frame);
                return;
            }
            _macSliding = false;
            borderSidebar.ClearValue(WidthProperty);
            borderSidebar.HorizontalAlignment = HAlign.Stretch;
            ApplyLayout();
        }
        top.RequestAnimationFrame(Frame);
    }

    #region The View menu

    private NativeMenu MacViewMenu()
    {
        var menu = new NativeMenu();
        void Fill()
        {
            var items = new List<NativeMenuItemBase>();
            var tabs = TabItems();
            for (var i = 0; i < tabs.Count; i++)
            {
                var tab = tabs[i];
                items.Add(MacMenus.Choice(AutomationProperties.GetName(tab) ?? string.Empty, lstTabs.SelectedItem == tab && !pageOverlay.IsVisible,
                    () => MacInWindow(() =>
                    {
                        ClosePage();
                        txtSearch.Text = string.Empty;
                        lstTabs.SelectedItem = tab;
                    })));
                ((NativeMenuItem)items[^1]).Gesture = new KeyGesture(Key.D1 + i, MacMenus.Cmd);
            }
            items.Add(MacMenus.Separator());
            items.Add(MacMenus.Item(MacSidebarHidden ? L.MacShowSidebar : L.MacHideSidebar, () => MacInWindow(ToggleMacSidebar),
                new KeyGesture(Key.S, MacMenus.Cmd | KeyModifiers.Control)));
            items.Add(MacMenus.Item(_tier == BodyTier.Stacked ? L.FullWindow : L.MiniWindow, () => MacInWindow(() => { _ = SnapAsync(); })));
            items.Add(MacMenus.Separator());
            items.Add(MacMenus.Item(L.MacMapZoomIn, () => mapView.ZoomBy(1.5), new KeyGesture(Key.OemPlus, MacMenus.Cmd)));
            items.Add(MacMenus.Item(L.MacMapZoomOut, () => mapView.ZoomBy(1 / 1.5), new KeyGesture(Key.OemMinus, MacMenus.Cmd)));
            items.Add(MacMenus.Item(L.MacMapReset, mapView.ResetView));
            items.Add(MacMenus.Separator());
            items.Add(MacMenus.Item(L.MenuLog, () => MacInWindow(() => ShowPage(L.MenuLog, MsgPage))));
            items.Add(MacMenus.Item(L.MenuTable, () => MacInWindow(() => ShowPage(L.MenuTable, TablePage))));
            items.Add(MacMenus.Separator());
            items.Add(MacMenus.Item(L.MacAppearance, () => MacInWindow(() => MacPress(conTheme.Content as Control))));
            MacMenus.Fill(menu, items);
        }
        menu.NeedsUpdate += (_, _) => Fill();
        Fill();
        return menu;
    }

    /// <summary>Does what a click on one of the window's own buttons or menu items does.</summary>
    private static void MacPress(Control? control)
    {
        switch (control)
        {
            case MenuItem { Command: { } command } item when command.CanExecute(item.CommandParameter):
                command.Execute(item.CommandParameter);
                break;
            case MenuItem item:
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                break;
            case Button button:
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                break;
        }
    }

    #endregion The View menu
}
