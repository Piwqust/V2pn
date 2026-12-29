namespace v2rayN.Desktop.Base;

public class WindowBase<TViewModel> : ReactiveWindow<TViewModel> where TViewModel : class
{
    public WindowBase()
    {
        // Everything but the main window is a v2rayN dialog; they share the V2pn dialog styling.
        if (this is not Views.MainWindow)
        {
            Classes.Add("dialog");
            Common.DialogChrome.Attach(this);
            Common.MacMenus.AttachBasic(this); // V2pn
        }
        Common.OffscreenMode.Attach(this); // V2pn
        Loaded += OnLoaded;
        Loaded += (s, e) =>
        {
            if (Owner != null && !ShowInTaskbar)
            {
                CanMinimize = false;
            }
        };
    }

    // V2pn: the dialogs' own title bar (Common/DialogFrame.cs). The frame goes round the content the moment XAML
    // assigns it, still empty. The window itself is set up for it when its template is applied in its first layout,
    // when it is about to be shown: its content is in place and it is not on the screen yet. (A window counts as
    // initialized from its constructor on, before its XAML has loaded, so OnInitialized is too early.)
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ContentProperty && this is not Views.MainWindow)
        {
            Common.DialogFrame.Wrap(this);
        }
    }

    protected override void OnApplyTemplate(Avalonia.Controls.Primitives.TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (this is not Views.MainWindow)
        {
            Common.DialogFrame.Apply(this);
        }
    }

    // V2pn: false for a window whose size says nothing about the next one it shows (Views/PopupWindow.cs).
    protected virtual bool RemembersSize => true;

    protected virtual void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (Classes.Contains("dialog"))
        {
            Common.SettingsKit.FollowTitles(this);
        }
        try
        {
            var sizeItem = RemembersSize ? ConfigTextHandler.GetWindowSizeItem(GetType().Name) : null;
            // V2pn: the main window also fits the screen on its first launch, before anything is saved.
            if (this is not Views.MainWindow)
            {
                PlaceDialog(sizeItem);
                return;
            }

            // The main window reopens on the monitor it was left on, while that monitor is still there.
            var saved = SavedScreen(sizeItem);
            var screen = saved ?? Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (screen is null)
            {
                return;
            }
            var (scaling, workingArea) = Common.OffscreenMode.WorkArea(screen);

            double width;
            double height;
            if (sizeItem is null)
            {
                // The design size, kept clear of the screen edges and the taskbar (1280x800 does not fit
                // a 1920x1080 laptop at 150%).
                width = Math.Min(Common.MacLook.Window.Width, (workingArea.Width / scaling) - 32);
                height = Math.Min(Common.MacLook.Window.Height, (workingArea.Height / scaling) - 32);
            }
            else
            {
                // The main window is held by MinWidth: it reopens as narrow as it was left, and its layout
                // follows that width (MainWindow.Adaptive.cs).
                width = Math.Min(sizeItem.Width, workingArea.Width / scaling);
                height = Math.Min(sizeItem.Height, workingArea.Height / scaling);
            }

            Width = width;
            Height = height;

            var frameDiff = (FrameSize ?? ClientSize) - ClientSize;
            var totalWidth = (width + frameDiff.Width) * scaling;
            var totalHeight = (height + frameDiff.Height) * scaling;

            var x = workingArea.X + ((workingArea.Width - totalWidth) / 2);
            var y = workingArea.Y + ((workingArea.Height - totalHeight) / 2);
            if (saved is not null && sizeItem is { X: { } sx, Y: { } sy })
            {
                x = Math.Clamp(sx, workingArea.X, Math.Max(workingArea.X, workingArea.X + workingArea.Width - totalWidth));
                y = Math.Clamp(sy, workingArea.Y, Math.Max(workingArea.Y, workingArea.Y + workingArea.Height - totalHeight));
            }
            Position = Common.OffscreenMode.Place(new PixelPoint((int)x, (int)y));
        }
        catch { }
    }

    /// <summary>
    /// V2pn: a dialog opens over the window it belongs to, on that window's screen, at the size it was left at and
    /// never larger than the screen. Centred on "the screen" it could land on another monitor than V2pn's window.
    /// A dialog that fits its height to its content (SizeToContent) keeps doing so.
    /// </summary>
    private void PlaceDialog(WindowSizeItem? sizeItem)
    {
        var owner = Owner as Window;
        var overOwner = owner is { IsVisible: true } && owner.WindowState != WindowState.Minimized;
        var screen = (overOwner ? Screens.ScreenFromWindow(owner!) : null) ?? Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is null)
        {
            return;
        }
        var (scaling, area) = Common.OffscreenMode.WorkArea(screen);
        var maxWidth = Math.Max(1, Math.Floor(area.Width / scaling) - 32);
        var maxHeight = Math.Max(1, Math.Floor(area.Height / scaling) - 32);
        var fitsHeight = SizeToContent is SizeToContent.Height or SizeToContent.WidthAndHeight;
        if (Common.MacLook.On)
        {
            // The sizes in the XAML were drawn for Windows' rows and fields; a Mac's are a little lower.
            (MinWidth, MinHeight) = (Common.MacLook.Dialog(MinWidth), Common.MacLook.Dialog(MinHeight));
            (Width, Height) = (Common.MacLook.Dialog(Width), Common.MacLook.Dialog(Height));
        }

        // A XAML minimum larger than the monitor overrides Height and hides bottom actions.
        MinWidth = Math.Min(MinWidth, maxWidth);
        MinHeight = Math.Min(MinHeight, maxHeight);
        if (!double.IsNaN(Width) || sizeItem is not null)
        {
            // Dialogs grew to fit the V2pn card frame; a width saved by v2rayN must not squeeze them back.
            var designWidth = double.IsNaN(Width) ? 0 : Width;
            Width = Math.Min(Math.Max(sizeItem?.Width ?? 0, designWidth), maxWidth);
        }
        if (SizeToContent is SizeToContent.Width or SizeToContent.WidthAndHeight)
        {
            MaxWidth = Math.Min(MaxWidth, maxWidth);
        }
        if (fitsHeight)
        {
            MaxHeight = Math.Min(MaxHeight, maxHeight);
        }
        else if (!double.IsNaN(Height) || sizeItem is not null)
        {
            Height = Math.Min(sizeItem?.Height ?? Height, maxHeight);
        }

        var width = double.IsNaN(Width) ? ClientSize.Width : Width;
        var height = fitsHeight || double.IsNaN(Height) ? Math.Min(ClientSize.Height, MaxHeight) : Height;
        var frameDiff = (FrameSize ?? ClientSize) - ClientSize;
        var totalWidth = (width + frameDiff.Width) * scaling;
        var totalHeight = (height + frameDiff.Height) * scaling;

        double centerX = area.X + (area.Width / 2.0);
        double centerY = area.Y + (area.Height / 2.0);
        if (overOwner)
        {
            var ownerSize = (owner!.FrameSize ?? owner.ClientSize) * scaling;
            centerX = owner.Position.X + (ownerSize.Width / 2);
            centerY = owner.Position.Y + (ownerSize.Height / 2);
        }
        var x = Math.Clamp(centerX - (totalWidth / 2), area.X, Math.Max(area.X, area.Right - totalWidth));
        var y = Math.Clamp(centerY - (totalHeight / 2), area.Y, Math.Max(area.Y, area.Bottom - totalHeight));
        Position = Common.OffscreenMode.Place(new PixelPoint((int)x, (int)y));

        // A window that fits its content grows after it opened (an answer arrives, more settings open): it keeps its
        // middle where it was and stays on the screen, instead of running off the bottom of it.
        if (SizeToContent != SizeToContent.Manual && !_staysOnScreen)
        {
            _staysOnScreen = true;
            SizeChanged += (_, e) => StayOnScreen(e);
        }
    }

    private bool _staysOnScreen;

    private void StayOnScreen(SizeChangedEventArgs e)
    {
        if (!e.HeightChanged || e.PreviousSize.Height <= 0 || WindowState != WindowState.Normal || Screens.ScreenFromWindow(this) is not { } screen)
        {
            return;
        }
        var scaling = screen.Scaling > 0 ? screen.Scaling : 1.0;
        var area = screen.WorkingArea;
        var height = e.NewSize.Height * scaling;
        var top = Position.Y - ((e.NewSize.Height - e.PreviousSize.Height) * scaling / 2);
        top = Math.Clamp(top, area.Y, Math.Max(area.Y, area.Bottom - height));
        Position = Common.OffscreenMode.Place(new PixelPoint(Position.X, (int)top));
    }

    // The screen that shows the saved window's title strip, or null (never saved, or that monitor is gone).
    private Screen? SavedScreen(WindowSizeItem? sizeItem)
    {
        if (sizeItem is not { X: { } x, Y: { } y })
        {
            return null;
        }
        foreach (var screen in Screens.All)
        {
            var strip = new PixelRect(x, y, Math.Max(1, (int)(sizeItem.Width * screen.Scaling)), (int)(40 * screen.Scaling));
            var visible = screen.WorkingArea.Intersect(strip);
            if (visible.Width >= 100 && visible.Height >= 10)
            {
                return screen;
            }
        }
        return null;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        // The main window saves its normal bounds itself (MainWindow.StorageUI); Width here may be the maximized size.
        // A dialog left maximized keeps the size it had before: it opens as a window again, not across the screen.
        if (this is Views.MainWindow || !RemembersSize || WindowState != WindowState.Normal)
        {
            return;
        }
        try
        {
            // A window that fits its content has no Height of its own.
            ConfigTextHandler.SaveWindowSizeItem(GetType().Name, double.IsNaN(Width) ? Bounds.Width : Width, double.IsNaN(Height) ? Bounds.Height : Height);
        }
        catch { }
    }
}
