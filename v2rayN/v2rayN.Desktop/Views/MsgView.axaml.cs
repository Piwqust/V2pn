using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class MsgView : ReactiveUserControl<MsgViewModel>
{
    private string _quick = "";
    private readonly StringBuilder _recentLog = new();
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
                txtMsg.Text = FilterQuick(_recentLog.ToString());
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
        //var lineCount = txtMsg.LineCount;
        //if (lineCount > ViewModel?.NumMaxMsg)
        //{
        //    var cutLine = txtMsg.Document.GetLineByNumber(lineCount - KeepLines);
        //    txtMsg.Document.Remove(0, cutLine.Offset);
        //}
        if (txtMsg.LineCount > ViewModel?.NumMaxMsg)
        {
            ClearMsg();
        }

        var line = msg.ToString() ?? "";
        if (_recentLog.Length + line.Length > 2_000_000) _recentLog.Clear();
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
