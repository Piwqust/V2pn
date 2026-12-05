using v2rayN.Desktop.Base;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

/// <summary>
/// Updates in a window of its own, not a panel over the main window: it can be moved anywhere, stays open while the
/// main window is used, and keeps its width. It belongs to the main window, so it opens over it, stays above it and
/// closes with it. Its title bar is the one every V2pn dialog has (Common/DialogFrame.cs), and it names the window. Its height follows what is shown, so "More settings" opening makes it taller.
/// </summary>
public sealed class UpdatesWindow : WindowBase<CheckUpdateViewModel>
{
    public UpdatesWindow(CheckUpdateViewModel? viewModel)
    {
        Title = L.TlUpdTitle;
        Width = 720;
        MinWidth = 560;
        MinHeight = 320;
        SizeToContent = SizeToContent.Height;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ViewModel = viewModel;
        // The dialog windows' button style makes every button a neutral key; this view sets its own (the solid
        // "Update" when there is news, the flat "More settings"), as it did over the main window. The frame keeps
        // the dialog colours: DialogChrome is attached by WindowBase either way.
        Classes.Remove("dialog");

        // The window's title bar names and closes it, on a Mac and elsewhere: the view's own heading would repeat it.
        var view = new CheckUpdateView { ViewModel = viewModel };
        view.gridHeader.IsVisible = false;
        // Straight into V2pn's frame (set in the window first it was styled twice).
        DialogFrame.SetContent(this, view);

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        };
    }
}
