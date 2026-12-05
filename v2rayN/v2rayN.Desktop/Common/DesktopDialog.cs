namespace v2rayN.Desktop.Common;

internal static class DesktopDialog
{
    internal static Window? MainWindow =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    // The popup (Views/PopupWindow.cs) open over a window; one at a time.
    private static Views.PopupWindow? Current(Window? owner) => owner?.OwnedWindows.OfType<Views.PopupWindow>().FirstOrDefault();

    internal static bool IsOpen(Window? owner) => Current(owner) != null;

    /// <summary>Shows <paramref name="content"/> in a popup over <paramref name="owner"/>; the task ends with what it was closed with.</summary>
    internal static Task<object?> ShowAsync(Window? owner, Control content)
    {
        if (owner == null || IsOpen(owner))
        {
            return Task.FromResult<object?>(null);
        }
        // A modal window needs one that is on the screen: V2pn comes out of the tray first.
        if (!owner.IsVisible)
        {
            (owner as Views.MainWindow)?.ShowHideWindow(true);
            if (!owner.IsVisible)
            {
                return Task.FromResult<object?>(null);
            }
        }
        return new Views.PopupWindow(content).ShowDialog<object?>(owner);
    }

    internal static void CloseCurrent(Window owner) => Current(owner)?.Close();

    internal static void Close(Control content, object? result = null)
    {
        if (TopLevel.GetTopLevel(content) is Views.PopupWindow popup && ReferenceEquals(popup.View, content))
        {
            popup.Close(result);
        }
    }

    /// <summary>Renames the popup <paramref name="content"/> is shown in (a view with more than one page).</summary>
    internal static void SetTitle(Control content, string title)
    {
        if (TopLevel.GetTopLevel(content) is Views.PopupWindow popup)
        {
            popup.Title = title;
        }
    }
}
