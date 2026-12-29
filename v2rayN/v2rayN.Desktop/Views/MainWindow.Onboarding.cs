using Avalonia.Automation;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using v2rayN.Desktop.Common;
using ObStep = ServiceLib.EV2pnFirstRunStep;
using ShapePath = Avalonia.Controls.Shapes.Path;
using Ellipse = Avalonia.Controls.Shapes.Ellipse;

namespace v2rayN.Desktop.Views;

/// <summary>
/// V2pn: the first-start walkthrough offers Connect on the import screen. Route and mode are optional
/// steps. Every choice is the same one the main screen offers later, made through the
/// same code, so nothing here is a separate setting. The step is saved, so a restart the walkthrough
/// itself causes (a language switch) comes back to it. Skipping leaves the first-run card on the map,
/// as before; people who had servers before the walkthrough existed never see it.
/// </summary>
public partial class MainWindow
{
    private ObStep _obStep;
    private ListBox? _obLanguage;
    private TextBox? _obLink;
    private bool _obImporting;
    private bool _obNarrow;
    private ContentControl? _obBody;
    private StackPanel? _obProgress;
    private TextBlock? _obProgressText;
    private Button? _obBack;
    private Button? _obSecondary;
    private Button? _obPrimary;
    private Action? _obPrimaryAction;
    private DispatcherTimer? _obTimer;
    private bool _obFinishing;
    private EventHandler<SizeChangedEventArgs>? _obSizeChanged;

    // Servers step.
    private readonly List<Button> _obImportRows = [];
    private Button? _obMove;
    private Panel? _obStatus;
    private TextBlock? _obStatusText;
    private ShapePath? _obStatusSpin;
    private PathIcon? _obStatusTick;
    private StackPanel? _obImportOptions;
    private StackPanel? _obConnectionSummary;
    private TextBlock? _obSummaryServer;
    private TextBlock? _obSummaryRoute;
    private TextBlock? _obSummaryMode;
    private TextBlock? _obImportMessage;
    private string? _obImportError;

    // Route and mode steps.
    private readonly Dictionary<RoutingPresetKind, Button> _obRouteRows = [];
    private Panel? _obRouteBusy;
    private TextBlock? _obRouteBusyText;
    private readonly Dictionary<bool, Button> _obModeRows = [];

    private bool OnboardingShown => onboardingHost.IsVisible;

    private int ServerCount() => ViewModel?.ProfilesViewModel.AllServersCount ?? 0;

    private bool ObBusy => _obImporting || _subUpdatesRunning > 0;
    private bool CanFinishWithConnection() => V2pnFirstRun.CanConnect(ServerCount(), ObBusy);

    /// <summary>On the first paint: the walkthrough for a fresh install, or for one a walkthrough restart left halfway.</summary>
    private async Task MaybeStartOnboardingAsync()
    {
        try
        {
            if (_config.UiItem.V2pnOnboarded)
            {
                return;
            }
            var hasServers = ((await ConfigDbQuery.ProfileItems(string.Empty))?.Count ?? 0) > 0;
            if (V2pnFirstRun.Resume(_config.UiItem.V2pnOnboardingStep, hasServers) is not { } step)
            {
                // Set up before the walkthrough existed (or moved whole from v2rayN): nothing to walk through.
                _config.UiItem.V2pnOnboarded = true;
                await ConfigTextHandler.SaveConfig();
                return;
            }
            ShowOnboarding(step);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("V2pn onboarding", ex);
        }
    }

    #region Shell

    private void ShowOnboarding(ObStep step)
    {
        if (!OnboardingShown)
        {
            _obFinishing = false;
            // Its servers step offers to move from the apps found.
            _ = SearchImportSourcesAsync();
            BuildOnboardingShell();
            // The first-run card would show through the scrim; it comes back if the walkthrough is skipped.
            scrollWelcome.Opacity = 0;
            // The window under the scrim is out of reach for the mouse already; this takes it out of the
            // Tab order and screen readers too, so Connect cannot be pressed behind the walkthrough.
            gridBody.IsEnabled = false;
            onboardingHost.IsVisible = true;
            onboardingHost.Opacity = 1;
            _obTimer ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => OnboardingTick());
            _obTimer.Start();
        }
        GoTo(step);
    }

    private void BuildOnboardingShell()
    {
        // The map stays faintly in sight behind: the walkthrough is part of the app, not a separate window.
        var scrim = new Border { Opacity = 0.96 };
        scrim.Bind(Border.BackgroundProperty, this.GetResourceObservable("V2ContentBackground"));

        _obLanguage = BuildLanguageSwitch();
        _obProgress = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        _obProgressText = new TextBlock { Classes = { "muted", "small" }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        var skip = TextButton(L.ObSkip, "ghost");
        skip.Click += async (_, _) => await FinishOnboardingAsync(connect: false);
        var header = new Grid { ColumnDefinitions = new("Auto,*,Auto"), Margin = new Thickness(0, 0, 0, 22) };
        header.Children.Add(_obLanguage);
        header.Children.Add(_obProgress);
        Grid.SetColumn(_obProgressText, 1);
        header.Children.Add(_obProgressText);
        Grid.SetColumn(skip, 2);
        header.Children.Add(skip);

        _obBack = TextButton(L.Back, "ghost");
        _obBack.Click += (_, _) => GoTo(_obStep - 1);
        _obSecondary = TextButton(string.Empty, "ghost");
        _obPrimary = new Button
        {
            Theme = this.FindResource("V2Button") as ControlTheme,
            Height = 42,
            MinWidth = 140,
            Padding = new Thickness(22, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _obPrimary.Click += (_, _) => _obPrimaryAction?.Invoke();
        var footer = new Grid { ColumnDefinitions = new("Auto,*,Auto,Auto"), ColumnSpacing = 8, Margin = new Thickness(0, 24, 0, 0) };
        footer.Children.Add(_obBack);
        // How the servers are coming along: in the footer, so it stays in sight while the step scrolls.
        _obStatusSpin = new ShapePath { Classes = { "spinner" }, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _obStatusTick = ObIcon("SemiIconTickCircle", "i14");
        _obStatusTick.Margin = new Thickness(0, 0, 8, 0);
        _obStatusTick.Bind(ForegroundProperty, this.GetResourceObservable("V2PingGood"));
        _obStatusText = new TextBlock { Classes = { "small" }, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        _obStatus = new DockPanel
        {
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Children = { _obStatusSpin, _obStatusTick, _obStatusText },
        };
        DockPanel.SetDock(_obStatusSpin, Dock.Left);
        DockPanel.SetDock(_obStatusTick, Dock.Left);
        Grid.SetColumn(_obStatus, 1);
        footer.Children.Add(_obStatus);
        Grid.SetColumn(_obSecondary, 2);
        footer.Children.Add(_obSecondary);
        Grid.SetColumn(_obPrimary, 3);
        footer.Children.Add(_obPrimary);

        _obBody = new ContentControl();
        // Only the middle scrolls: the steps and the way forward stay in sight however long a step is.
        var bodyScroll = new ScrollViewer
        {
            Content = _obBody,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Padding = new Thickness(0, 0, 4, 0),
        };
        var layout = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(header);
        layout.Children.Add(footer);
        layout.Children.Add(bodyScroll);

        var card = new Border
        {
            Classes = { "floating" },
            Width = 540,
            Margin = new Thickness(16),
            Padding = new Thickness(32, 26, 32, 26),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = layout,
        };
        // One width for every step, so the card does not jump between them; narrower only in a narrow window.
        void Fit(Size size)
        {
            card.MaxHeight = size.Height > 0 ? Math.Max(1, size.Height - 32) : double.PositiveInfinity;
            card.Width = size.Width > 0 ? Math.Clamp(size.Width - 32, 1, 540) : 540;
            var narrow = _obNarrow = card.Width < 440;
            card.Padding = narrow ? new Thickness(14) : new Thickness(32, 26, 32, 26);
            _obPrimary.MinWidth = narrow ? 0 : 140;
            _obPrimary.Padding = new Thickness(narrow ? 12 : 22, 0);
            _obSecondary.IsVisible = !narrow && _obStep == ObStep.Done && CanFinishWithConnection();
        }
        DetachOnboardingSizeHandler();
        _obSizeChanged = (_, e) => Fit(e.NewSize);
        onboardingHost.SizeChanged += _obSizeChanged;
        Fit(onboardingHost.Bounds.Size);
        onboardingHost.Children.Clear();
        onboardingHost.Children.Add(scrim);
        onboardingHost.Children.Add(card);
    }

    private void DetachOnboardingSizeHandler()
    {
        if (_obSizeChanged is { } handler)
        {
            onboardingHost.SizeChanged -= handler;
            _obSizeChanged = null;
        }
    }

    private void GoTo(ObStep step)
    {
        if (_obBody == null || _obProgress == null)
        {
            return;
        }
        _obStep = (ObStep)Math.Clamp((int)step, (int)ObStep.Servers, (int)ObStep.Done);
        _config.UiItem.V2pnOnboardingStep = (int)_obStep;
        _ = ConfigTextHandler.SaveConfig();

        // Bars, not dots: the length of the road is visible at once, and the filled part grows.
        _obProgress.Children.Clear();
        // The import card is complete on its own. Only explicit customization has a sequence.
        _obLanguage!.IsVisible = _obStep == ObStep.Servers;
        _obProgress.IsVisible = _obProgressText!.IsVisible = _obStep != ObStep.Servers;
        const int visibleSteps = (int)ObStep.Done - (int)ObStep.Route + 1;
        var index = (int)_obStep - (int)ObStep.Route;
        for (var i = 0; i < visibleSteps; i++)
        {
            var bar = new Border { Width = 22, Height = 4, CornerRadius = new CornerRadius(2) };
            bar.Bind(Border.BackgroundProperty, this.GetResourceObservable(i <= index ? "V2Accent" : "V2Border"));
            _obProgress.Children.Add(bar);
        }
        _obProgressText.Text = string.Format(L.ObStepOf, index + 1, visibleSteps);

        _obBack!.IsVisible = _obStep != ObStep.Servers;
        _obPrimary!.IsVisible = true;
        _obSecondary!.IsVisible = false;
        _obStatus!.IsVisible = false;
        _obBody.Content = _obStep switch
        {
            ObStep.Servers => BuildServersStep(),
            ObStep.Route => BuildRouteStep(),
            ObStep.Mode => BuildModeStep(),
            _ => BuildDoneStep(),
        };
        if (_obBody.Content is Control content)
        {
            _ = Motion.Enter(content, dy: 8, ms: 220);
        }
    }

    private void SetPrimary(string text, bool accent, Action action)
    {
        _obPrimary!.Content = text;
        _obPrimary.Classes.Set("accent", accent);
        _obPrimaryAction = action;
    }

    private void OnboardingTick()
    {
        if (!OnboardingShown)
        {
            _obTimer?.Stop();
            return;
        }
        if (_obStep == ObStep.Servers)
        {
            RefreshServersStatus();
        }
    }

    private async Task FinishOnboardingAsync(bool connect)
    {
        if (!OnboardingShown || _obFinishing || (connect && !CanFinishWithConnection()))
        {
            return;
        }
        _obFinishing = true;
        try
        {
            var (onboarded, step) = (_config.UiItem.V2pnOnboarded, _config.UiItem.V2pnOnboardingStep);
            try
            {
                _config.UiItem.V2pnOnboarded = true;
                _config.UiItem.V2pnOnboardingStep = 0;
                if (await ConfigTextHandler.SaveConfig() != 0)
                {
                    throw new IOException("Could not save onboarding completion.");
                }
            }
            catch (Exception ex)
            {
                _config.UiItem.V2pnOnboarded = onboarded;
                _config.UiItem.V2pnOnboardingStep = step;
                Logging.SaveLog(nameof(FinishOnboardingAsync), ex);
                ShowUnexpectedError(ex);
                return;
            }
            _obTimer?.Stop();
            onboardingHost.Transitions ??= [new Avalonia.Animation.DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(200) }];
            onboardingHost.Opacity = 0;
            await Task.Delay(210);
            DetachOnboardingSizeHandler();
            onboardingHost.IsVisible = false;
            onboardingHost.Children.Clear();
            if (_obLink != null)
            {
                _obLink.Text = null;
                _obLink = null;
            }
            scrollWelcome.Opacity = 1;
            gridBody.IsEnabled = true;
            if (connect && CanFinishWithConnection() && !_quitStarted)
            {
                BtnConnect_Click(null, new RoutedEventArgs());
            }
        }
        finally
        {
            _obFinishing = false;
        }
    }

    #endregion Shell

    #region Steps

    private ListBox BuildLanguageSwitch()
    {
        var language = new ListBox
        {
            Classes = { "mode" },
            Theme = this.FindResource("V2Segmented") as ControlTheme,
            HorizontalAlignment = HorizontalAlignment.Left,
            Items =
            {
                new ListBoxItem { Content = "English", Tag = "en" },
                new ListBoxItem { Content = "Русский", Tag = "ru" },
            },
            SelectedIndex = CultureInfo.CurrentUICulture.Name.StartsWith("ru", StringComparison.OrdinalIgnoreCase) ? 1 : 0,
        };
        AutomationProperties.SetName(language, L.ObLanguage);
        language.SelectionChanged += async (_, _) =>
        {
            if (language.SelectedItem is ListBoxItem { Tag: string code } && !CultureInfo.CurrentUICulture.Name.StartsWith(code, StringComparison.OrdinalIgnoreCase))
            {
                await SwitchLanguageAsync(code);
            }
        };

        return language;
    }

    /// <summary>
    /// The interface strings are read once when the window is built, so a new language needs a restart;
    /// the walkthrough comes back on its first step, in the new language.
    /// </summary>
    private async Task SwitchLanguageAsync(string code)
    {
        try
        {
            _config.UiItem.CurrentLanguage = code;
            _config.UiItem.V2pnOnboardingStep = (int)ObStep.Servers;
            await ConfigTextHandler.SaveConfig();
            CultureInfo.CurrentUICulture = new CultureInfo(code);
            ShowToast(ToastKind.Info, L.ObLanguageRestart);
            await Task.Delay(500);
            if (ProcUtils.RebootAsAdmin(false))
            {
                await RequestQuitAsync();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("V2pn onboarding language", ex);
        }
    }

    private Button BuildObImportButton(TextBox link)
    {
        var add = TextButton(L.ObPaste, "accent");
        add.HorizontalAlignment = HorizontalAlignment.Stretch;
        add.HorizontalContentAlignment = HorizontalAlignment.Center;
        add.Height = 42;
        add.Margin = new Thickness(0, 10, 0, 0);
        link.TextChanging += (_, _) =>
        {
            add.Content = string.IsNullOrWhiteSpace(link.Text) ? L.ObPaste : L.ObAdd;
            _obImportError = null;
            RefreshServersStatus();
        };
        async Task Submit()
        {
            if (string.IsNullOrWhiteSpace(link.Text))
            {
                await AddServerViaClipboardAsync();
            }
            else
            {
                await RunObImportAsync(() => ImportServerTextAsync(link.Text));
            }
        }
        add.Click += async (_, _) => await Submit();
        link.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await Submit();
            }
        };
        return add;
    }

    private async Task RunObImportAsync(Func<Task> import)
    {
        if (ObBusy || _obFinishing)
        {
            return;
        }
        _obImporting = true;
        _obImportError = null;
        RefreshServersStatus();
        try
        {
            await import();
        }
        catch (Exception ex)
        {
            // An import exception may contain a private subscription URL.
            Logging.SaveLog($"V2pn onboarding import: {ex.GetType().Name}");
            _obImportError = L.LoginAddFailed;
        }
        finally
        {
            _obImporting = false;
            RefreshServersStatus();
        }
    }

    private Border? _obLoginCard;
    private TextBlock? _obTitle;

    private Control BuildServersStep()
    {
        var step = new StackPanel();
        _obTitle = StepTitle(L.ObWelcomeTitle);
        step.Children.Add(_obTitle);
        var panel = _obImportOptions = new StackPanel();
        step.Children.Add(panel);
        panel.Children.Add(StepLead(L.ObWelcomeLead));
        _obLoginCard = new Border { Classes = { "routegroup" }, Margin = new Thickness(-4, 12, -4, 0), Child = ProviderLoginRow() };
        var loginFirst = V2pnEdition.Instance.Marker != null;
        if (loginFirst)
        {
            panel.Children.Add(_obLoginCard);
        }

        // Do not read the clipboard until asked. Keep subscription tokens out of screen recordings and undo history.
        _obLink = new TextBox
        {
            PlaceholderText = "https://…  /  vless://…  /  vmess://…",
            PasswordChar = '●',
            IsUndoEnabled = false,
            Margin = new Thickness(0, 16, 0, 0),
        };
        AutomationProperties.SetName(_obLink, L.ObLink);
        ToolTip.SetTip(_obLink, L.ObLinkHint);
        panel.Children.Add(_obLink);
        panel.Children.Add(BuildObImportButton(_obLink));

        _obImportMessage = new TextBlock { Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetLiveSetting(_obImportMessage, Avalonia.Automation.AutomationLiveSetting.Polite);
        _obImportMessage.Bind(ForegroundProperty, this.GetResourceObservable("V2Unsafe"));
        panel.Children.Add(_obImportMessage);

        var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), ItemSpacing = 6, LineSpacing = 4 };
        var sub = TextButton(L.ObManual, "ghost");
        sub.Click += (_, _) =>
        {
            _obImportError = null;
            ViewModel?.ProfilesViewModel.AddSubCmd.Execute().Subscribe();
        };
        actions.Children.Add(sub);
        if (Utils.IsWindows())
        {
            var scan = TextButton(L.HandQr, "ghost");
            ToolTip.SetTip(scan, L.ObQrHint);
            scan.Click += (_, _) => ViewModel?.AddServerViaScanCmd.Execute().Subscribe();
            actions.Children.Add(scan);
        }
        panel.Children.Add(actions);
        if (!loginFirst)
        {
            panel.Children.Add(_obLoginCard);
        }
        var moves = new StackPanel();
        panel.Children.Add(moves);
        _ = FillObSourcesAsync(moves);

        _obSummaryServer = SummaryText();
        _obSummaryRoute = SummaryText();
        _obSummaryMode = SummaryText();
        var editConnection = TextButton(L.ObEditConnection, "subtle");
        editConnection.Classes.Add("small");
        editConnection.HorizontalAlignment = HorizontalAlignment.Left;
        editConnection.Margin = new Thickness(0, 6, 0, 0);
        editConnection.Click += (_, _) => GoTo(ObStep.Route);
        _obConnectionSummary = new StackPanel
        {
            Margin = new Thickness(0, 16, 0, 0),
            Spacing = 6,
            Children = { _obSummaryServer, _obSummaryMode, _obSummaryRoute, editConnection },
        };
        step.Children.Add(_obConnectionSummary);
        RefreshServersStatus();
        return step;
    }

    private static TextBlock SummaryText() => new()
    {
        TextWrapping = TextWrapping.Wrap,
        MaxLines = 2,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    // Discovery can finish after a user starts typing. Replace only the rows beneath the editor.
    private async Task FillObSourcesAsync(StackPanel panel)
    {
        _obImportRows.Clear();
        _obMove = null;
        var search = SearchImportSourcesAsync();
        if (!search.IsCompleted)
        {
            panel.Children.Add(new TextBlock
            {
                Classes = { "muted", "small" }, Text = L.ObLooking, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 16, 0, 0),
            });
        }
        var sources = await search;
        if (_obImportOptions?.Children.Contains(panel) != true || !OnboardingShown || _obStep != ObStep.Servers)
        {
            return;
        }
        panel.Children.Clear();
        _importSources = sources;
        var usable = sources.Where(s => !s.Locked).ToList();
        if (sources.Count > 0)
        {
            panel.Children.Add(Divider(L.ImportFound));
            var rows = new StackPanel { Spacing = 2 };
            var ticks = usable.Count > 1;
            var all = usable.Concat(sources.Where(s => s.Locked)).ToList();
            // Match the welcome card. Hidden apps start unchecked on both screens.
            var visible = Math.Min(ImportRowsShown, all.Count);
            var hidden = new List<Control>();
            foreach (var (source, index) in all.Select((s, i) => (s, i)))
            {
                var row = ImportRow(source, ticks && !source.Locked, index < visible, UpdateObMove);
                if (!source.Locked)
                {
                    _obImportRows.Add(row);
                }
                row.IsVisible = index < visible;
                if (!row.IsVisible)
                {
                    hidden.Add(row);
                }
                rows.Children.Add(row);
            }
            if (hidden.Count > 0)
            {
                var more = TextButton(string.Format(L.ImportMoreApps, hidden.Count) + "  ⌄", "subtle");
                more.Classes.Add("small");
                more.HorizontalAlignment = HorizontalAlignment.Left;
                more.Margin = new Thickness(4, 2, 0, 0);
                AutomationProperties.SetName(more, string.Format(L.ImportShowMoreApps, hidden.Count));
                more.Click += (_, _) =>
                {
                    hidden.ForEach(r => r.IsVisible = true);
                    more.IsVisible = false;
                };
                rows.Children.Add(more);
            }
            panel.Children.Add(new Border { Classes = { "routegroup" }, Margin = new Thickness(-4, 0, -4, 0), Child = rows });
            if (usable.Count > 0)
            {
                _obMove = new Button
                {
                    Theme = this.FindResource("V2Button") as ControlTheme,
                    Classes = { "subtle" },
                    Height = 42,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 14, 0, 0),
                };
                _obMove.Click += async (_, _) => await RunObImportAsync(ObMoveAsync);
                panel.Children.Add(_obMove);
                UpdateObMove();
            }
        }
    }

    private void UpdateObMove()
    {
        if (_obMove == null)
        {
            return;
        }
        if (_obImportRows.Count == 1)
        {
            _obMove.Content = string.Format(L.ImportMoveFrom, ((ImportSource)_obImportRows[0].Tag!).Name);
            _obMove.IsEnabled = true;
            return;
        }
        var picked = _obImportRows.Count(r => r.Classes.Contains("active"));
        _obMove.Content = picked > 0 ? L.ImportMoveApps(picked) : L.ImportMoveSelected;
        _obMove.IsEnabled = picked > 0;
    }

    private async Task ObMoveAsync()
    {
        var picked = _obImportRows.Count == 1
            ? [(ImportSource)_obImportRows[0].Tag!]
            : _obImportRows.Where(r => r.Classes.Contains("active")).Select(r => (ImportSource)r.Tag!).ToList();
        if (picked.Count == 0 || _obMove == null)
        {
            return;
        }
        if (picked is [{ V2rayN: { } install }])
        {
            // The whole-folder move restarts V2pn with v2rayN's settings, routing included.
            await MoveFromV2rayNAsync(install, fromWelcome: true);
            return;
        }
        _obMove.IsEnabled = false;
        _obImportError = null;
        _obMove.Content = L.ObMoving;
        var moving = MoveForeignAsync(picked);
        // The subscriptions download one after another; the status line under the tiles counts the servers meanwhile.
        RefreshServersStatus();
        if (await moving)
        {
            _obMove.Content = "✓ " + L.ObMoved;
            _obImportRows.ForEach(r => r.IsEnabled = false);
        }
        else
        {
            UpdateObMove();
        }
        RefreshServersStatus();
    }

    private void RefreshServersStatus()
    {
        if (_obStatus == null || _obStep != ObStep.Servers || !OnboardingShown)
        {
            return;
        }
        var count = ServerCount();
        var downloading = ObBusy;
        if (_obTitle != null)
        {
            _obTitle.Text = count > 0 ? L.ObDoneTitle : L.ObWelcomeTitle;
        }
        _obLanguage!.IsEnabled = !downloading;
        if (_obImportOptions != null)
        {
            _obImportOptions.IsVisible = count == 0;
            _obImportOptions.IsEnabled = !downloading;
            if (count > 0 && !string.IsNullOrEmpty(_obLink?.Text))
            {
                _obLink.Text = null;
            }
        }
        if (_obImportMessage != null)
        {
            _obImportMessage.IsVisible = !downloading && count == 0 && _obImportError.IsNotEmpty();
            _obImportMessage.Text = _obImportError;
        }
        if (_obConnectionSummary != null)
        {
            _obConnectionSummary.IsVisible = count > 0;
            _obConnectionSummary.IsEnabled = !downloading;
            _obSummaryServer!.Text = string.Format(L.ObServerSummary, _serverName ?? L.NoServer);
            _obSummaryMode!.Text = string.Format(L.ObModeSummary, OnboardingConnectionMode());
            _obSummaryRoute!.Text = string.Format(L.ObRouteSummary, OnboardingRoute());
            ToolTip.SetTip(_obSummaryServer, _obSummaryServer.Text);
            ToolTip.SetTip(_obSummaryRoute, _obSummaryRoute.Text);
        }
        _obStatus.IsVisible = downloading || count > 0;
        _obStatusSpin!.IsVisible = downloading;
        _obStatusTick!.IsVisible = !downloading && count > 0;
        _obStatusText!.Text = downloading
            ? _subUpdatesRunning > 0 ? L.ObDownloading : L.ObImporting
            : string.Format(L.ObServersReady, L.ServerCount(count));
        ToolTip.SetTip(_obStatusText, _obStatusText.Text);
        _obPrimary!.IsVisible = CanFinishWithConnection();
        if (CanFinishWithConnection())
        {
            SetPrimary(L.ObConnect, accent: true, () => _ = FinishOnboardingAsync(connect: true));
        }
        else
        {
            _obPrimaryAction = null;
        }
    }

    private string OnboardingConnectionMode() => _config.UiItem.V2pnPreferTun ? L.ModeVpn
        : ConnectionPrefs.ProxyMethod(_config) switch
        {
            ESysProxyType.Unchanged => L.LocalOnly,
            ESysProxyType.Pac => L.ProxyModePac,
            _ => L.ProxyMethodSystem,
        };

    private string OnboardingRoute() => SelectedRouteName() ?? "—";

    private Control BuildRouteStep()
    {
        var rows = new StackPanel { Spacing = 2 };
        _obRouteRows.Clear();
        foreach (var (kind, icon, hint) in new[]
                 {
                     (RoutingPresetKind.RussiaDirect, "SemiIconBranch", L.RouteRussiaDirectHint),
                     (RoutingPresetKind.BlockedOnly, "SemiIconFilterStroked", L.RouteBlockedOnlyHint),
                     (RoutingPresetKind.All, "SemiIconGlobeStroke", L.RouteAllHint),
                 })
        {
            var row = OptionRow(icon, RoutingPresets.Title(kind), hint, recommended: kind == RoutingPresetKind.RussiaDirect);
            row.Click += async (_, _) => await SelectPresetAsync(kind);
            _obRouteRows[kind] = row;
            rows.Children.Add(row);
        }

        var ads = new ToggleSwitch
        {
            IsChecked = togBlockAds.IsChecked,
            OnContent = null,
            OffContent = null,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(ads, L.BlockAds);
        // The main screen's switch does the work, so both stay in step.
        ads.IsCheckedChanged += (_, _) => togBlockAds.IsChecked = ads.IsChecked;
        var adsText = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Classes = { "routetitle" }, Text = L.BlockAds },
                new TextBlock { Classes = { "routehint" }, Text = L.BlockAdsHint, TextWrapping = TextWrapping.Wrap },
            },
        };
        var adsIcon = new Border { Classes = { "routeicon", "plain" }, Child = ObIcon("SemiIconShield", "i16") };
        Grid.SetColumn(adsText, 1);
        Grid.SetColumn(ads, 2);
        var adsRow = new Grid
        {
            ColumnDefinitions = new("Auto,*,Auto"),
            ColumnSpacing = 12,
            Margin = new Thickness(8, 10, 4, 0),
            Children = { adsIcon, adsText, ads },
        };

        _obRouteBusyText = new TextBlock { Classes = { "small" }, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        _obRouteBusy = new DockPanel
        {
            Margin = new Thickness(2, 12, 0, 0),
            IsVisible = false,
            Children = { new ShapePath { Classes = { "spinner" }, Margin = new Thickness(0, 0, 8, 0), [DockPanel.DockProperty] = Dock.Left }, _obRouteBusyText },
        };

        SetPrimary(L.ObNext, accent: true, () => GoTo(ObStep.Mode));
        RefreshOnboardingRoute();
        return new StackPanel
        {
            Children =
            {
                StepTitle(L.ObRouteTitle),
                StepLead(L.ObRouteLead),
                new Border { Classes = { "routegroup" }, Margin = new Thickness(-4, 0, -4, 0), Child = rows },
                _obRouteBusy,
                adsRow,
            },
        };
    }

    /// <summary>The route rows follow the active rule set, whoever changed it.</summary>
    private void RefreshOnboardingRoute()
    {
        if (_obRouteRows.Count == 0)
        {
            return;
        }
        var kind = RoutingPresets.KindOf(ViewModel?.StatusBarViewModel.SelectedRouting?.Id);
        foreach (var (k, row) in _obRouteRows)
        {
            row.Classes.Set("active", k == kind);
        }
    }

    /// <summary>The Russian mode downloads its lists first; the step says so instead of looking stuck.</summary>
    private void OnboardingRouteBusy(string? text, bool failed)
    {
        if (_obRouteBusy == null || _obStep != ObStep.Route)
        {
            return;
        }
        _obRouteBusy.IsVisible = text != null;
        _obRouteBusyText!.Text = text;
        if (_obRouteBusy.Children.FirstOrDefault() is ShapePath spin)
        {
            spin.IsVisible = !failed;
        }
        foreach (var row in _obRouteRows.Values)
        {
            row.IsEnabled = text == null || failed;
        }
    }

    private Control BuildModeStep()
    {
        var needsAdmin = Utils.IsWindows() && !Utils.IsAdministrator();
        var rows = new StackPanel { Spacing = 2 };
        _obModeRows.Clear();
        var proxyHint = ConnectionPrefs.ProxyMethod(_config) switch
        {
            ESysProxyType.Unchanged => string.Format(L.LocalOnlyTip, AppManager.Instance.GetLocalPort(EInboundProtocol.socks)),
            ESysProxyType.Pac => L.ProxyModePac,
            _ => L.ObModeProxyHint,
        };
        var proxy = OptionRow("SemiIconGlobeStroke", L.ModeProxy, proxyHint);
        var vpn = OptionRow("SemiIconShieldStroked", L.ModeVpn, needsAdmin ? $"{L.ObModeVpnHint} {L.ObModeVpnAdmin}" : L.ObModeVpnHint);
        _obModeRows[false] = proxy;
        _obModeRows[true] = vpn;
        foreach (var (tun, row) in _obModeRows)
        {
            // Only the choice is saved: the administrator question comes with the first connection,
            // the way the switch under Connect does it, instead of restarting in the middle of the walkthrough.
            row.Click += async (_, _) =>
            {
                _config.UiItem.V2pnPreferTun = tun;
                await ConfigTextHandler.SaveConfig();
                SyncModeSelection();
                RefreshOnboardingMode();
            };
            rows.Children.Add(row);
        }
        SetPrimary(L.ObNext, accent: true, () => GoTo(ObStep.Done));
        RefreshOnboardingMode();
        return new StackPanel
        {
            Children =
            {
                StepTitle(L.ObModeTitle),
                StepLead(L.ObModeLead),
                new Border { Classes = { "routegroup" }, Margin = new Thickness(-4, 0, -4, 0), Child = rows },
            },
        };
    }

    private void RefreshOnboardingMode()
    {
        foreach (var (tun, row) in _obModeRows)
        {
            row.Classes.Set("active", tun == _config.UiItem.V2pnPreferTun);
        }
    }

    private Control BuildDoneStep()
    {
        var count = ServerCount();
        var ready = CanFinishWithConnection();
        var badge = new Border
        {
            Width = 52,
            Height = 52,
            CornerRadius = new CornerRadius(26),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 2, 0, 18),
            Child = ObIcon(ready ? "SemiIconTickCircle" : "SemiIconInfoCircle", "i24"),
        };
        badge.Bind(Border.BackgroundProperty, this.GetResourceObservable(ready ? "V2PingGoodSoft" : "V2AccentSoft"));
        if (badge.Child is PathIcon icon)
        {
            icon.Width = icon.Height = 26;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.Bind(ForegroundProperty, this.GetResourceObservable(ready ? "V2PingGood" : "V2Accent"));
        }

        var summary = new StackPanel
        {
            Spacing = 0,
            Children =
            {
                SummaryRow(L.ObSumServers, ready ? L.ServerCount(count) : L.ObNone, ObStep.Servers),
                SummaryRow(L.ObSumServer, ready && txtHeaderTitle.Text.IsNotEmpty() ? txtHeaderTitle.Text! : "—", null),
                SummaryRow(L.ObSumRoute, OnboardingRoute(), ObStep.Route),
                SummaryRow(L.ObSumMode, OnboardingConnectionMode(), ObStep.Mode),
            },
        };
        var summaryBox = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 4),
            Margin = new Thickness(0, 20, 0, 0),
            Child = summary,
        };
        summaryBox.Bind(Border.BackgroundProperty, this.GetResourceObservable("V2CardMutedBackground"));

        if (ready)
        {
            SetPrimary(L.ObConnect, accent: true, () => _ = FinishOnboardingAsync(connect: true));
            _obSecondary!.Content = L.ObNotNow;
            _obSecondary.IsVisible = !_obNarrow;
            _obSecondary.Click -= ObNotNow;
            _obSecondary.Click += ObNotNow;
        }
        else
        {
            SetPrimary(L.ObFinish, accent: true, () => _ = FinishOnboardingAsync(connect: false));
        }
        return new StackPanel
        {
            Children =
            {
                badge,
                StepTitle(ready ? L.ObDoneTitle : L.ObDoneNoServersTitle),
                StepLead(ready ? L.ObDoneLead : L.ObDoneNoServersLead),
                summaryBox,
            },
        };
    }

    private void ObNotNow(object? sender, RoutedEventArgs e) => _ = FinishOnboardingAsync(connect: false);

    #endregion Steps

    #region Pieces

    private static TextBlock StepTitle(string text) =>
        new() { Classes = { "display", "h3" }, Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 24 };

    private static TextBlock StepLead(string text) =>
        new() { Classes = { "muted" }, Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 20, Margin = new Thickness(0, 8, 0, 0) };

    private Button TextButton(string text, string cls) =>
        new() { Theme = this.FindResource("V2Button") as ControlTheme, Classes = { cls }, Content = text, VerticalAlignment = VerticalAlignment.Center };

    private PathIcon ObIcon(string key, string cls) =>
        new() { Classes = { cls }, Data = this.TryFindResource(key, out var geometry) ? geometry as Geometry : null };

    private static Grid Divider(string text)
    {
        var line = () => new Border { Classes = { "hairline" }, VerticalAlignment = VerticalAlignment.Center };
        var label = new TextBlock { Classes = { "muted", "small" }, Text = text };
        var right = line();
        Grid.SetColumn(label, 1);
        Grid.SetColumn(right, 2);
        return new Grid
        {
            ColumnDefinitions = new("*,Auto,*"),
            ColumnSpacing = 10,
            Margin = new Thickness(0, 18, 0, 14),
            Children = { line(), label, right },
        };
    }

    /// <summary>An option in the same look as the routing modes: icon, title, hint, radio.</summary>
    private Button OptionRow(string icon, string title, string hint, bool recommended = false)
    {
        var titleLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        titleLine.Children.Add(new TextBlock { Classes = { "routetitle" }, Text = title });
        if (recommended)
        {
            titleLine.Children.Add(new Border { Classes = { "recommend" }, Child = new TextBlock { Text = L.Recommended } });
        }
        var text = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { titleLine, new TextBlock { Classes = { "routehint" }, Text = hint, TextWrapping = TextWrapping.Wrap } },
        };
        var radio = new Panel
        {
            Classes = { "routeradio" },
            Children = { new Ellipse { Classes = { "routering" } }, new Ellipse { Classes = { "routedot" } } },
        };
        Grid.SetColumn(text, 1);
        Grid.SetColumn(radio, 2);
        var row = new Button
        {
            Theme = this.FindResource("V2SideRow") as ControlTheme,
            Classes = { "routeoption" },
            Content = new Grid
            {
                ColumnDefinitions = new("Auto,*,Auto"),
                ColumnSpacing = 12,
                Children = { new Border { Classes = { "routeicon" }, Child = ObIcon(icon, "i16") }, text, radio },
            },
        };
        AutomationProperties.SetName(row, title);
        return row;
    }

    private Grid SummaryRow(string label, string value, ObStep? step)
    {
        var change = TextButton(L.ObChange, "ghost");
        change.Classes.Add("small");
        change.Bind(ForegroundProperty, this.GetResourceObservable("V2Accent"));
        change.IsVisible = step != null;
        change.Click += (_, _) => GoTo(step!.Value);
        var name = new TextBlock { Classes = { "muted" }, Text = label, VerticalAlignment = VerticalAlignment.Center };
        var shown = new TextBlock { Text = value, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(shown, value);
        Grid.SetColumn(shown, 1);
        Grid.SetColumn(change, 2);
        return new Grid
        {
            ColumnDefinitions = new("Auto,*,Auto"),
            ColumnSpacing = 8,
            MinHeight = 44,
            Children = { name, shown, change },
        };
    }

    #endregion Pieces
}
