using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class MsgView : ReactiveUserControl<MsgViewModel>
{
    private string _quick = "";
    // Everything of late, for the quick filters; the window shows the last lines of what passes the chosen one.
    private readonly StringBuilder _recentLog = new();
    private const int RecentLength = 2_000_000;
    private const int KeepLines = 400;

    /// <summary>The last <paramref name="count"/> lines of <paramref name="text"/>, from the start of a line.</summary>
    private static string LastLines(string text, int count)
    {
        var at = text.EndsWith('\n') ? text.Length - 1 : text.Length;
        for (var i = 0; i < count; i++)
        {
            at = at <= 0 ? -1 : text.LastIndexOf('\n', at - 1);
            if (at < 0) return text;
        }
        return text[(at + 1)..];
    }

    private string FilterQuick(string text) => _quick.Length == 0 ? text :
        string.Join("", System.Text.RegularExpressions.Regex.Split(text, @"(?<=\n)")
            .Where(s => System.Text.RegularExpressions.Regex.IsMatch(s, _quick)));

    public MsgView()
    {
        InitializeComponent();
        foreach (var (title,pattern) in new (string,string)[] {
            (MainWindow.Txt("Все","All"),""),
            (MainWindow.Txt("Ошибки","Errors"),"(?i)error|failed|exception|denied|timeout|ошиб|не удалось"),
            (MainWindow.Txt("Подключения","Connections"),"(?i)connect|accepted|restart|listen|подключ|запуск"),
            (MainWindow.Txt("Обновления","Updates"),"(?i)updat|download|subscript|обнов|подпис") })
        {
            var b = new Button { Content = title, Classes = { "ghost","small" } };
            b.Bind(ThemeProperty,b.GetResourceObservable("V2Button"));
            b.Click += (_,_) =>
            {
                _quick = pattern;
                foreach (var filter in quickFilters.Children.OfType<Button>())
                {
                    filter.Classes.Set("accent", filter == b);
                    filter.Classes.Set("ghost", filter != b);
                }
                txtMsg.Text = LastLines(FilterQuick(_recentLog.ToString()), KeepLines);
                if (togScrollToEnd.IsChecked ?? true) txtMsg.ScrollToEnd();
            };
            quickFilters.Children.Add(b);
        }
        txtMsg.TextArea.TextView.Options.EnableHyperlinks = false;
        txtMsg.Document.TextChanged += (_, _) => panelEmpty.IsVisible = txtMsg.Document.TextLength == 0;

        this.WhenActivated(disposables =>
        {
            this.Bind(ViewModel, vm => vm.MsgFilter, v => v.cmbMsgFilter.Text).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.AutoRefresh, v => v.togAutoRefresh.IsChecked).DisposeWith(disposables);

            ViewModel.ShowMsgInteraction.RegisterHandler(interaction =>
            {
                var msg = interaction.Input;
                ShowMsg(msg);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);
        });

        TextEditorKeywordHighlighter.Attach(txtMsg, Global.LogLevelColors.ToDictionary(
                kv => kv.Key,
                kv => (IBrush)new SolidColorBrush(Color.Parse(kv.Value))
            ));
    }

    private void ShowMsg(object msg)
    {
        if (txtMsg.LineCount > ViewModel?.NumMaxMsg)
        {
            // The oldest lines go. Wiping the window here took the lines a person was reading, and all of the log with them.
            txtMsg.Text = LastLines(txtMsg.Text, KeepLines);
        }

        var line = msg.ToString() ?? "";
        if (_recentLog.Length + line.Length > RecentLength)
        {
            _recentLog.Remove(0, Math.Min(_recentLog.Length, Math.Max(line.Length, RecentLength / 4)));
        }
        _recentLog.Append(line);
        txtMsg.AppendText(FilterQuick(line));
        if (togScrollToEnd.IsChecked ?? true)
        {
            txtMsg.ScrollToEnd();
            // Let layout finish without a nested dispatcher loop during a native window drag.
            Dispatcher.UIThread.Post(() =>
            {
                if (togScrollToEnd.IsChecked ?? true)
                {
                    txtMsg.ScrollTo(txtMsg.LineCount, 0, AvaloniaEdit.Rendering.VisualYPosition.TextBottom, txtMsg.Bounds.Height, 0);
                }
            }, DispatcherPriority.Background);
        }
    }

    public void ClearMsg()
    {
        _recentLog.Clear();
        txtMsg.Clear();
        txtMsg.AppendText($"----- {L.LogCleared} -----\n");
    }

    private void menuMsgViewSelectAll_Click(object? sender, RoutedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            txtMsg.TextArea.Focus();
            txtMsg.SelectAll();
        }, DispatcherPriority.Render);
    }

    private async void menuMsgViewCopy_Click(object? sender, RoutedEventArgs e)
    {
        var data = txtMsg.SelectedText.TrimEx();
        await AvaUtils.SetClipboardData(this, data);
    }

    private async void menuMsgViewCopyAll_Click(object? sender, RoutedEventArgs e)
    {
        var data = txtMsg.Text.TrimEx();
        await AvaUtils.SetClipboardData(this, data);
    }

    private void menuMsgViewClear_Click(object? sender, RoutedEventArgs e)
    {
        ClearMsg();
    }
}
