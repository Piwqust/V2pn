using System.Runtime.InteropServices;
using Avalonia.VisualTree;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

// With V2PN_PERF (MainWindow.Debug.cs): how long the window's thread keeps input waiting, and when V2pn's other windows
// come up and go. V2PN_PERF_STALLS=<ms> turns on a thread that asks for a turn at input priority again and again and
// writes every wait of at least that long ("held"): a click or a key would have waited as long. Every window writes
// "opened" and "painted" (its first frame is on screen) and "closed". Each line starts with the time of day, so a
// script takes the lines between the command it dropped and the next one. "dialogclose" closes the in-window dialog.
public partial class MainWindow
{
    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint milliseconds);

    private FileSystemWatcher? _stallCommands;

    private void InitDebugStalls()
    {
        if (_perfFolder is not { } folder)
        {
            return;
        }

        // MainWindow.Debug.cs's watcher passes over these names, and this one over that one's.
        _stallCommands = new FileSystemWatcher(folder) { EnableRaisingEvents = true };
        _stallCommands.Created += (_, e) =>
        {
            var name = Path.GetFileName(e.FullPath);
            var dot = name.LastIndexOf('.');
            name = dot > 0 ? name[..dot] : name;
            if (name != "dialogclose" && name != "pagedown" && !name.StartsWith("search-", StringComparison.Ordinal)
                && !name.StartsWith("row-", StringComparison.Ordinal) && !name.StartsWith("scroll-", StringComparison.Ordinal)
                && !name.StartsWith("page-", StringComparison.Ordinal) && !name.StartsWith("find-", StringComparison.Ordinal)
                && !name.StartsWith("edit-", StringComparison.Ordinal))
            {
                return;
            }
            var asked = System.Diagnostics.Stopwatch.GetTimestamp();
            Dispatcher.UIThread.Post(() =>
            {
                try
                {
                    File.Delete(e.FullPath);
                }
                catch (IOException)
                {
                }
                DebugStallCommand(name);
                DebugTraceAction(name, asked);
            });
        };

        Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => DebugNoteWindow(window), handledEventsToo: true);
        Window.WindowClosedEvent.AddClassHandler<Window>((window, _) => DebugPerfLine(FormattableString.Invariant(
            $"{DateTime.Now:HH:mm:ss.fff} closed {window.GetType().Name}")), handledEventsToo: true);

        if (!int.TryParse(Environment.GetEnvironmentVariable("V2PN_PERF_STALLS"), out var atLeast) || atLeast <= 0)
        {
            return;
        }
        if (OperatingSystem.IsWindows())
        {
            // Sleeping a millisecond means up to 16 otherwise, and a wait would be missed by that much.
            _ = timeBeginPeriod(1);
        }
        var turn = new ManualResetEventSlim();
        new Thread(() =>
        {
            while (true)
            {
                Thread.Sleep(4);
                var asked = System.Diagnostics.Stopwatch.GetTimestamp();
                turn.Reset();
                Dispatcher.UIThread.Post(turn.Set, DispatcherPriority.Input);
                turn.Wait();
                var held = System.Diagnostics.Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
                if (held >= atLeast)
                {
                    DebugPerfLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} held={held:0}"));
                }
            }
        })
        { IsBackground = true, Name = "V2pn perf stalls" }.Start();
    }

    // "search-<text>" types the text into the sidebar's search (empty after the dash clears it), "row-<n>" picks the
    // sidebar list's row n as a click would, "scroll-<n>" brings row n into view. In a window the main one owns
    // (Settings): "page-<n>" picks entry n of its navigation, "find-<text>" types into its search. "edit-<n>" opens
    // the editor of the server table's row n; "pagedown" scrolls that window's form one screen down.
    private void DebugStallCommand(string name)
    {
        var dash = name.IndexOf('-');
        var rest = dash < 0 ? string.Empty : name[(dash + 1)..];
        switch (dash < 0 ? name : name[..dash])
        {
            case "dialogclose":
                DesktopDialog.CloseCurrent(this);
                break;
            case "search":
                txtSearch.Text = rest;
                break;
            case "row" when int.TryParse(rest, out var row):
                lstRows.SelectedIndex = row;
                break;
            case "scroll" when int.TryParse(rest, out var at):
                lstRows.ScrollIntoView(at);
                break;
            case "pagedown":
                foreach (var form in OwnedWindows.SelectMany(w => w.GetVisualDescendants()).OfType<ScrollViewer>().Where(v => v.Name is "svForm" or "svContent"))
                {
                    form.PageDown();
                }
                break;
            case "edit" when int.TryParse(rest, out var server):
                if (ViewModel?.ProfilesViewModel is { } profiles && server < profiles.ProfileItems.Count)
                {
                    profiles.SelectedProfile = profiles.ProfileItems[server];
                    profiles.SelectedProfiles = [profiles.SelectedProfile];
                    profiles.EditServerCmd.Execute().Subscribe();
                }
                break;
            case "page" when int.TryParse(rest, out var page):
                if (OwnedNamed<ListBox>("lstNav") is { } nav)
                {
                    nav.SelectedIndex = page;
                }
                break;
            case "find":
                if (OwnedNamed<TextBox>("txtSearch") is { } search)
                {
                    search.Text = rest;
                }
                break;
        }
    }

    private T? OwnedNamed<T>(string name) where T : Control =>
        OwnedWindows.SelectMany(w => w.GetVisualDescendants()).OfType<T>().FirstOrDefault(c => c.Name == name);

    private async void DebugNoteWindow(Window window)
    {
        var name = window.GetType().Name;
        try
        {
            DebugPerfLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} opened {name}"));
            if (Avalonia.Rendering.Composition.ElementComposition.GetElementVisual(window)?.Compositor is { } compositor)
            {
                await compositor.RequestCompositionBatchCommitAsync().Rendered;
                DebugPerfLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} painted {name}"));
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(DebugNoteWindow), ex);
        }
    }
}
