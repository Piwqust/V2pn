using Avalonia.VisualTree;
using DialogHostAvalonia;

namespace v2rayN.Desktop.Common;

internal static class DesktopDialog
{
    internal static Window? MainWindow =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    // A dialog window's DialogHost sits under its title bar (DialogFrame).
    internal static bool IsOpen(Window? owner) =>
        DialogFrame.Body(owner) is DialogHost { IsOpen: true } or DialogHost { CurrentSession: not null };

    internal static Task<object?> ShowAsync(Window? owner, Control content) =>
        DialogFrame.Body(owner) is DialogHost { IsOpen: false, CurrentSession: null } host && host.IsAttachedToVisualTree()
            ? DialogHost.Show(content, host)
            : Task.FromResult<object?>(null);

    internal static void CloseCurrent(Window owner) => CurrentSession(owner)?.Close();

    internal static void Close(Control content, object? result = null)
    {
        var owner = TopLevel.GetTopLevel(content) as Window ?? MainWindow;
        if (CurrentSession(owner) is { } session && ReferenceEquals(session.Content, content))
        {
            session.Close(result);
        }
    }

    private static DialogSession? CurrentSession(Window? owner) =>
        DialogFrame.Body(owner) is DialogHost { CurrentSession: { IsEnded: false } session } ? session : null;
}
