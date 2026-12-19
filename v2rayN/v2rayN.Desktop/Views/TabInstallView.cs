using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Layout;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.Views.EditionLooks;

namespace v2rayN.Desktop.Views;

/// <summary>How the question about a provider's tab ended; the window does the rest (MainWindow.TabInstall.cs).</summary>
public enum TabInstallAnswer
{
    /// <summary>The tab is downloaded, checked and recorded.</summary>
    Installed,

    /// <summary>The subscription of the link, without the tab.</summary>
    SubscriptionOnly,

    /// <summary>The tab was here already: its subscription goes into it.</summary>
    AddToTab,

    /// <summary>V2pn has nothing to say of the provider: the subscription is asked about as any other.</summary>
    Ordinary,
}

/// <summary>
/// A provider's button (V2pnAddLink with a partner): what its tab is, how large, what it may and may not do, asked before
/// anything of it is downloaded; then the download with its progress. Everything it says of the provider comes from
/// V2pn's signed index, nothing from the link itself. Closes with a <see cref="TabInstallAnswer"/>, or null for a no.
/// </summary>
public sealed class TabInstallView : UserControl, IPopupView
{
    public string PopupTitle => L.InstallWindow;

    private readonly V2pnAddLink _link;
    private readonly bool _known;
    private readonly Func<CancellationToken, Task<V2pnTabOffer>> _ask;
    private readonly CancellationTokenSource _closed = new();
    private CancellationTokenSource? _download;
    private Bitmap? _mark;

    /// <param name="offer">The answer already being waited for.</param>
    /// <param name="ask">Asks for it once more.</param>
    /// <param name="known">The link's subscription is in V2pn already.</param>
    public TabInstallView(V2pnAddLink link, Task<V2pnTabOffer> offer, Func<CancellationToken, Task<V2pnTabOffer>> ask, bool known)
    {
        _link = link;
        _known = known;
        _ask = ask;
        Width = TabSheet.Width;
        if (offer.IsCompletedSuccessfully)
        {
            Show(offer.Result);
        }
        else
        {
            _ = WaitAsync(offer);
        }
        DetachedFromVisualTree += (_, _) =>
        {
            _closed.Cancel();
            _download?.Cancel();
        };
    }

    private string LinkName => _link.Name ?? _link.Partner ?? string.Empty;

    private void Close(TabInstallAnswer? answer) => DesktopDialog.Close(this, answer);

    private async Task WaitAsync(Task<V2pnTabOffer> offer)
    {
        var cancel = TabSheet.Button(L.InstallCancel, () => Close(null), cancel: true);
        Content = TabSheet.Build(null, L.InstallLooking, null, [TabSheet.Busy(L.InstallLookingText)], [cancel]);
        try
        {
            Show(await offer);
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(TabInstallView), ex);
            Show(new V2pnTabOffer(V2pnTabOfferState.NoIndex));
        }
    }

    private void Show(V2pnTabOffer offer)
    {
        if (_closed.IsCancellationRequested)
        {
            return;
        }
        var listing = offer.Listing;
        // Nothing is known of the provider, or it has only colours: the subscription is an ordinary question.
        if (_link.HasSubscription && offer.State is V2pnTabOfferState.Unknown or V2pnTabOfferState.Expired or V2pnTabOfferState.NoTab)
        {
            Close(TabInstallAnswer.Ordinary);
            return;
        }
        switch (offer.State)
        {
            case V2pnTabOfferState.NoIndex:
                Content = TabSheet.Build(null, L.InstallNoListTitle, null, [TabSheet.Text($"{L.InstallNoListText} {L.InstallFailedText}"), .. Plain()],
                [
                    _link.HasSubscription
                        ? TabSheet.Button(L.InstallSubOnly, () => Close(TabInstallAnswer.SubscriptionOnly))
                        : TabSheet.Button(L.InstallClose, () => Close(null), cancel: true),
                    TabSheet.Button(L.InstallAgain, () => _ = WaitAsync(_ask(_closed.Token)), main: true),
                ]);
                return;
            case V2pnTabOfferState.Unknown or V2pnTabOfferState.Expired or V2pnTabOfferState.NoTab:
                var text = offer.State == V2pnTabOfferState.Unknown ? string.Format(L.InstallUnknownText, LinkName)
                    : string.Format(offer.State == V2pnTabOfferState.Expired ? L.InstallExpiredText : L.InstallNoTabText, listing!.Name);
                Content = TabSheet.Build(null, L.InstallUnknownTitle, null, [TabSheet.Text(text)],
                    [TabSheet.Button(L.InstallClose, () => Close(null), main: true, cancel: true)]);
                return;
            case V2pnTabOfferState.Foreign:
                var host = Utils.TryUri(_link.SubscriptionUrl)?.Host ?? _link.SubscriptionUrl;
                Content = TabSheet.Build(Tile(listing!), L.InstallForeignTitle, new(string.Format(L.InstallForeignLine, HomeOf(listing!)), Good: false),
                    [TabSheet.Text(string.Format(L.InstallForeignText, listing!.Name, host)), .. Plain()],
                    [
                        TabSheet.Button(L.InstallForeignAdd, () => Close(TabInstallAnswer.SubscriptionOnly)),
                        TabSheet.Button(L.InstallForeignNo, () => Close(null), main: true, cancel: true),
                    ]);
                break;
            case V2pnTabOfferState.Ready when offer.Installed:
                Content = TabSheet.Build(Tile(listing!), string.Format(L.InstallAddTitle, listing!.Name), Checked(listing),
                    [TabSheet.Text(L.InstallAddText), .. Plain()],
                    [
                        TabSheet.Button(L.InstallCancel, () => Close(null), cancel: true),
                        TabSheet.Button(L.LinkAddYes, () => Close(TabInstallAnswer.AddToTab), main: true),
                    ]);
                break;
            default:
                Ask(listing!);
                break;
        }
        if (_mark == null && listing != null)
        {
            _ = BringMarkAsync(offer);
        }
    }

    /// <summary>The mark comes a moment later than the words: the question does not wait for it.</summary>
    private async Task BringMarkAsync(V2pnTabOffer offer)
    {
        try
        {
            if (await Task.Run(() => V2pnPartners.Instance.TabMarkAsync(offer.Listing!, _closed.Token), _closed.Token) is { } bytes && !_closed.IsCancellationRequested)
            {
                _mark = new Bitmap(new MemoryStream(bytes));
                if (_tile != null)
                {
                    _tile.Child = Scene.Mark(_mark, offer.Listing!.Name, AccentOf(offer.Listing), "#FFFFFF", TabSheet.MarkSize);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            // A picture that does not decode leaves the letter.
            Logging.SaveLog(nameof(TabInstallView), ex);
        }
    }

    private Decorator? _tile;

    private Control Tile(V2pnPartnerListing listing)
    {
        var accent = AccentOf(listing);
        var on = Appearance.OnAccent(Color.Parse(accent));
        _tile = new Decorator { Child = Scene.Mark(_mark, listing.Name, accent, $"#{on.R:X2}{on.G:X2}{on.B:X2}", TabSheet.MarkSize) };
        return _tile;
    }

    private static string AccentOf(V2pnPartnerListing listing) => listing.Tab?.Accent ?? "#FF3D1F";

    /// <summary>The site a person knows the provider by: its domain without a "*.".</summary>
    private static string HomeOf(V2pnPartnerListing listing)
    {
        var domain = listing.Domains.FirstOrDefault(d => d is not ("localhost" or "127.0.0.1")) ?? listing.Domains[0];
        return domain.StartsWith("*.", StringComparison.Ordinal) ? domain[2..] : domain;
    }

    private TabSheetLine Checked(V2pnPartnerListing listing) => new(_link.HasSubscription
        ? string.Format(L.InstallChecked, Utils.TryUri(_link.SubscriptionUrl)?.Host ?? HomeOf(listing))
        : string.Format(L.InstallCheckedAlone, HomeOf(listing)), Good: true);

    private void Ask(V2pnPartnerListing listing, string? problem = null)
    {
        var size = L.FileSize(listing.Zip.Size);
        var move = _link.HasSubscription && _known;
        var parts = new List<Control>();
        if (move)
        {
            parts.Add(TabSheet.Text(string.Format(L.InstallMoveText, size)));
        }
        else
        {
            parts.Add(TabSheet.Tiles((size, L.InstallDownloads), (listing.Tab!.Screens.ToString(CultureInfo.CurrentCulture), L.InstallScreens(listing.Tab.Screens))));
            parts.Add(TabSheet.Lists(Can(listing), [L.InstallNoCode, L.InstallNoOthers, L.InstallNoLies]));
        }
        if (!move)
        {
            parts.AddRange(Plain());
        }
        if (problem != null)
        {
            parts.Add(TabSheet.Problem(problem, L.InstallFailedText));
        }
        var bar = TabSheet.Bar(out var fill);
        parts.Add(bar);

        // While it downloads the same two buttons mean "stop" and "how far": the sheet does not change under the pointer.
        var other = TabSheet.Button(move ? L.InstallMoveNo : _link.HasSubscription ? L.InstallSubOnly : L.InstallNotNow, () =>
        {
            if (_download is { } running)
            {
                running.Cancel();
            }
            else
            {
                Close(move || !_link.HasSubscription ? null : TabInstallAnswer.SubscriptionOnly);
            }
        }, cancel: move || !_link.HasSubscription);
        var main = TabSheet.Button(problem != null ? L.InstallAgain : move ? L.InstallMoveYes : L.InstallYes, () => { }, main: true);
        main.Click += (_, _) => _ = DownloadAsync(listing, main, other, bar, fill);

        Content = TabSheet.Build(Tile(listing), string.Format(move ? L.InstallMoveTitle : L.InstallTitle, listing.Name),
            move ? new TabSheetLine(L.InstallMoveChecked, Good: true) : Checked(listing), parts, [other, main]);
    }

    /// <summary>A subscription over plain http can be read and changed on the way: the person decides knowing it, as with any other link.</summary>
    private IEnumerable<Control> Plain() => _link.SubscriptionUrl.StartsWith(Global.HttpProtocol, StringComparison.OrdinalIgnoreCase)
                                            && Utils.TryUri(_link.SubscriptionUrl) is not { IsLoopback: true }
        ? [TabSheet.Problem(L.LinkAddPlainHttpTitle, L.LinkAddPlainHttp)]
        : [];

    private static List<string> Can(V2pnPartnerListing listing)
    {
        var can = new List<string> { L.InstallCanShow, L.InstallCanConnect, L.InstallCanOpen };
        foreach (var (grant, words) in new[]
                 {
                     (V2pnPartnerGrants.Account, L.InstallCanAsk), (V2pnPartnerGrants.Lock, L.InstallCanLock),
                     (V2pnPartnerGrants.Routing, L.InstallCanRoute), (V2pnPartnerGrants.Transport, L.InstallCanTune), (V2pnPartnerGrants.Core, L.InstallCanTune),
                 })
        {
            if (listing.Allows(grant) && !can.Contains(words))
            {
                can.Add(words);
            }
        }
        return can;
    }

    private async Task DownloadAsync(V2pnPartnerListing listing, Button main, Button other, Control bar, Border fill)
    {
        if (_download != null)
        {
            return;
        }
        using var run = _download = new CancellationTokenSource();
        var total = listing.Zip.Size;
        void Say(long here)
        {
            main.Content = string.Format(L.InstallProgress, L.FileSize(here), L.FileSize(total));
            fill.Width = TabSheet.BarWidth * Math.Clamp(here / (double)total, 0.02, 1);
        }
        try
        {
            main.IsEnabled = false;
            other.Content = L.InstallCancel;
            bar.Opacity = 1;
            AutomationProperties.SetLiveSetting(main, AutomationLiveSetting.Polite);
            Say(0);
            // A few kilobytes are here before the eye has read the button: the bar still runs through once.
            var shown = Task.Delay(500, run.Token);
            var partner = await Task.Run(() => V2pnPartners.Instance.InstallTabAsync(listing, here => Dispatcher.UIThread.Post(() =>
            {
                if (_download == run)
                {
                    Say(here);
                }
            }), run.Token), run.Token);
            if (partner != null)
            {
                Say(total);
                await shown;
                Close(TabInstallAnswer.Installed);
                return;
            }
            _download = null;
            Ask(listing, L.InstallFailed);
        }
        catch (OperationCanceledException)
        {
            _download = null;
            if (_closed.IsCancellationRequested)
            {
                return;
            }
            // Stopped in the last moment: the tab may be in place already.
            if (V2pnEdition.Instance.IsFrom(listing.Id) && V2pnPartners.Instance.Get(listing.Id) != null)
            {
                Close(TabInstallAnswer.Installed);
                return;
            }
            Ask(listing);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(TabInstallView), ex);
            _download = null;
            Ask(listing, L.InstallFailed);
        }
    }
}

/// <summary>What the person chose about a tab they delete.</summary>
public enum TabRemoveAnswer
{
    /// <summary>The tab goes, its subscriptions move to V2pn's own list.</summary>
    KeepSubscription,

    /// <summary>The tab goes with its subscriptions.</summary>
    Everything,
}

/// <summary>"Delete the tab?": with a subscription here it asks about that too, and keeping it is the main answer.</summary>
public sealed class TabRemoveView : UserControl, IPopupView
{
    public string PopupTitle => L.InstallWindow;

    /// <param name="until">The term of its subscription, as the provider sent it.</param>
    public TabRemoveView(V2pnPartner partner, bool hasSubscription, string? until, bool connected)
    {
        Width = TabSheet.Width;
        var accent = Editions.AccentOf(partner);
        var on = Appearance.OnAccent(Color.Parse(accent));
        var mark = Scene.Mark(partner, accent, $"#{on.R:X2}{on.G:X2}{on.B:X2}", TabSheet.MarkSize);
        var cancel = TabSheet.Button(L.InstallCancel, () => DesktopDialog.Close(this), cancel: true);
        var title = string.Format(L.RemoveTabTitle, partner.Name);
        if (!hasSubscription)
        {
            Content = TabSheet.Build(mark, title, null, [TabSheet.Text(L.RemoveTabAlone)],
                [cancel, TabSheet.Button(L.RemoveTabYes, () => DesktopDialog.Close(this, TabRemoveAnswer.KeepSubscription), main: true)]);
            return;
        }
        var parts = new List<Control> { TabSheet.Text(L.RemoveTabText) };
        if (connected)
        {
            parts.Add(TabSheet.Text(L.RemoveTabConnected));
        }
        Content = TabSheet.Build(mark, title, new TabSheetLine(until != null ? string.Format(L.RemoveTabUntil, until) : L.RemoveTabHere, Good: true), parts,
        [
            cancel,
            TabSheet.Button(L.RemoveTabAll, () => DesktopDialog.Close(this, TabRemoveAnswer.Everything)),
            TabSheet.Button(L.RemoveTabKeep, () => DesktopDialog.Close(this, TabRemoveAnswer.KeepSubscription), main: true),
        ]);
    }
}

/// <summary>The line under a sheet's title: what V2pn checked, with a tick, or what does not fit, in red.</summary>
internal sealed record TabSheetLine(string Text, bool Good);

/// <summary>
/// The look the questions about a provider's tab share: its mark and the question, what V2pn checked, the numbers, what the tab
/// can and cannot do, and the answers across the whole width with the main one last. All of it is V2pn's own: nothing of
/// the provider's but its mark, its name and its colour behind a letter.
/// </summary>
internal static class TabSheet
{
    public const double Width = 480;
    public const double MarkSize = 48;
    private const double Side = 24;
    public const double BarWidth = Width - (Side * 2);

    public static Control Build(Control? mark, string title, TabSheetLine? line, IReadOnlyList<Control> parts, IReadOnlyList<Button> answers)
    {
        var words = new StackPanel
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Classes = { "spagetitle" }, Text = title, TextWrapping = TextWrapping.Wrap } },
        };
        if (line != null)
        {
            var colour = line.Good ? "V2Safe" : "V2Unsafe";
            var icon = Glyph(line.Good ? "SemiIconTick" : "SemiIconAlertCircle", 14, colour);
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 1, 0, 0);
            var text = new TextBlock { Classes = { "small" }, Text = line.Text, TextWrapping = TextWrapping.Wrap };
            text.Bind(TextBlock.ForegroundProperty, text.GetResourceObservable(colour));
            words.Children.Add(Columns("Auto,*", 6, icon, text));
        }
        var stack = new StackPanel { Spacing = 16, Margin = new Thickness(Side, 20, Side, 20) };
        stack.Children.Add(mark == null ? words : Columns("Auto,*", 14, mark, words));
        foreach (var part in parts)
        {
            stack.Children.Add(part);
        }
        // The main answer takes the room the others leave.
        var row = Columns(string.Join(",", answers.Select((_, i) => i == answers.Count - 1 ? "*" : "Auto")), 8, [.. answers]);
        row.Margin = new Thickness(0, 4, 0, 0);
        stack.Children.Add(row);
        if (answers.Count > 0)
        {
            var main = answers[^1];
            stack.AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => main.Focus(), DispatcherPriority.Background);
        }
        return stack;
    }

    public static Button Button(string text, Action act, bool main = false, bool cancel = false)
    {
        var button = new Button
        {
            Content = text,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            IsDefault = main,
            IsCancel = cancel,
        };
        if (main)
        {
            button.Classes.Add("accent");
        }
        button.Bind(StyledElement.ThemeProperty, button.GetResourceObservable("V2Button"));
        button.Click += (_, _) => act();
        return button;
    }

    public static Control Text(string text) => new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 21 };

    public static Control Busy(string text) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 10,
        Margin = new Thickness(0, 10),
        Children =
        {
            new Avalonia.Controls.Shapes.Path { Classes = { "spinner" }, VerticalAlignment = VerticalAlignment.Center },
            new TextBlock { Classes = { "muted" }, Text = text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap },
        },
    };

    public static Control Problem(string title, string text)
    {
        var words = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Classes = { "small" }, Text = text, TextWrapping = TextWrapping.Wrap },
            },
        };
        AutomationProperties.SetLiveSetting(words, AutomationLiveSetting.Assertive);
        AutomationProperties.SetName(words, $"{title} {text}");
        var icon = Glyph("SemiIconAlertCircle", 16, "V2Unsafe");
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 2, 0, 0);
        var box = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12), Child = Columns("Auto,*", 10, icon, words) };
        box.Bind(Border.BackgroundProperty, box.GetResourceObservable("V2UnsafeSoft"));
        return box;
    }

    /// <summary>The numbers of the question, side by side: each with the word for it underneath.</summary>
    public static Control Tiles(params (string Number, string Word)[] tiles)
    {
        return Columns(string.Join(",", tiles.Select(_ => "*")), 8, [.. tiles.Select(t =>
        {
            var tile = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 10),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = t.Number, FontSize = 20, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Classes = { "muted", "small" }, Text = t.Word },
                    },
                },
            };
            tile.Bind(Border.BackgroundProperty, tile.GetResourceObservable("V2CardMutedBackground"));
            return (Control)tile;
        })]);
    }

    /// <summary>What the tab can do beside what it cannot.</summary>
    public static Control Lists(IReadOnlyList<string> can, IReadOnlyList<string> cannot)
    {
        static Control List(string title, IReadOnlyList<string> lines, bool good)
        {
            var list = new StackPanel { Spacing = 7, Children = { new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 1) } } };
            foreach (var line in lines)
            {
                var icon = Glyph(good ? "SemiIconTick" : "SemiIconClose", 12, good ? "V2Safe" : "V2Unsafe");
                icon.VerticalAlignment = VerticalAlignment.Top;
                icon.Margin = new Thickness(0, 3, 0, 0);
                list.Children.Add(Columns("Auto,*", 8, icon, new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap }));
            }
            return list;
        }
        return Columns("*,*", 20, List(L.InstallCan, can, good: true), List(L.InstallCannot, cannot, good: false));
    }

    /// <summary>How far the download is. It keeps its place from the start, so nothing moves when it begins.</summary>
    public static Control Bar(out Border fill)
    {
        fill = new Border
        {
            CornerRadius = new CornerRadius(2),
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = 0,
            Transitions = [new DoubleTransition { Property = Layoutable.WidthProperty, Duration = TimeSpan.FromMilliseconds(220) }],
        };
        fill.Bind(Border.BackgroundProperty, fill.GetResourceObservable("V2Accent"));
        var track = new Border
        {
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Opacity = 0,
            Margin = new Thickness(0, 0, 0, -8),
            Child = fill,
            Transitions = [new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(120) }],
        };
        track.Bind(Border.BackgroundProperty, track.GetResourceObservable("V2TabTrack"));
        return track;
    }

    private static PathIcon Glyph(string key, double size, string colour)
    {
        var icon = new PathIcon { Width = size, Height = size };
        icon.Bind(PathIcon.DataProperty, icon.GetResourceObservable(key));
        icon.Bind(PathIcon.ForegroundProperty, icon.GetResourceObservable(colour));
        return icon;
    }

    private static Grid Columns(string widths, double gap, params Control[] cells)
    {
        var grid = new Grid { ColumnDefinitions = new(widths), ColumnSpacing = gap };
        for (var i = 0; i < cells.Length; i++)
        {
            Grid.SetColumn(cells[i], i);
            grid.Children.Add(cells[i]);
        }
        return grid;
    }
}
