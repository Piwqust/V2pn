using Avalonia.VisualTree;
using v2rayN.Desktop.Base;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

/// <summary>A view that names the window it is shown in (<see cref="PopupWindow"/>).</summary>
internal interface IPopupView
{
    string PopupTitle { get; }

    /// <summary>True for a view with a scrolling area of its own between a fixed top and bottom.</summary>
    bool ScrollsItself => false;
}

/// <summary>
/// What used to be a card over the main window ("My IP", backup, appearance, site and app rules, a QR code and the
/// rest) in a window of its own, built like every other V2pn window (Common/DialogFrame.cs): its title bar names,
/// moves and closes it. It is as tall as its content and no taller than the screen, not the main window, so less of it
/// has to scroll. Modal over the window that asked, as the card was; DesktopDialog opens and closes it.
/// </summary>
public sealed class PopupWindow : WindowBase<object>
{
    private readonly ScrollViewer _holder;

    // Keep navigation and feedback visible when a small working area limits the window.
    internal static Grid WithTabs(Control navigation, ScrollViewer body, TextBlock message, Thickness margin)
    {
        var line = new Border { Classes = { "hairline" } };
        var feedback = new ScrollViewer { MaxHeight = 92, Content = message };
        var layout = new Grid
        {
            Margin = margin, RowSpacing = 12,
            RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"),
            Children = { navigation, line, body, feedback }
        };
        Grid.SetRow(line, 1);
        Grid.SetRow(body, 2);
        Grid.SetRow(feedback, 3);
        return layout;
    }

    public PopupWindow(Control view)
    {
        View = view;
        Title = (view as IPopupView)?.PopupTitle ?? Global.AppName;
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        // As in UpdatesWindow: these views style their own buttons, as they did over the main window.
        Classes.Remove("dialog");
        // The view goes in a holder so that it can leave again: one is kept and shown a second time (backup).
        // The holder scrolls what a small screen has no room for; a view with its own scrolling area keeps the height.
        _holder = new ScrollViewer
        {
            Content = view,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = view is IPopupView { ScrollsItself: true }
                ? Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
                : Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
        DialogFrame.SetContent(this, _holder);

        KeyDown += (_, e) =>
        {
            // A view with its own Cancel button answers Esc with it.
            if (e.Key == Key.Escape && !e.Handled && !this.GetVisualDescendants().OfType<Button>().Any(b => b.IsCancel && b.IsEffectivelyVisible))
            {
                Close();
                e.Handled = true;
            }
        };
    }

    public Control View { get; }

    // One window class for many views: a size saved for one would be given to the next.
    protected override bool RemembersSize => false;

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _holder.Content = null;
    }
}
