using Avalonia.Automation;
using Avalonia.Layout;
using Avalonia.Media;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

/// <summary>
/// "Copy diagnostics": the report for support, shown in full before anything is copied. It is built from an
/// allow list (V2pnDiagnostics), so it carries no links, keys, server addresses or names.
/// </summary>
public sealed class DiagnosticsView : UserControl, IPopupView
{
    public string PopupTitle => L.DiagTitle;

    public DiagnosticsView(string report, Func<IpInfoView>? ipView = null, bool startWithIp = false)
    {
        Width = 640;

        var close = new Button { Classes = { "ghost" }, Content = L.Close };
        close.Bind(ThemeProperty, close.GetResourceObservable("V2Button"));
        close.Click += (_, _) => DesktopDialog.Close(this);

        // A bug report on GitHub with this very text in its log field: nothing is sent until the person presses
        // Submit there, and they see the text first.
        var report_ = new Button { Classes = { "ghost" }, Content = L.DiagReport };
        report_.Bind(ThemeProperty, report_.GetResourceObservable("V2Button"));
        ToolTip.SetTip(report_, L.DiagReportTip);
        report_.Click += (_, _) => ExternalLink.Open(V2pnInfo.BugReportUrl(report));

        var copied = new TextBlock { Classes = { "srowhint" }, VerticalAlignment = VerticalAlignment.Center, IsVisible = false, Text = L.DiagCopied };
        AutomationProperties.SetLiveSetting(copied, AutomationLiveSetting.Polite);
        var copy = new Button { Classes = { "accent" }, Content = L.DiagCopy };
        copy.Bind(ThemeProperty, copy.GetResourceObservable("V2Button"));
        copy.Click += async (_, _) =>
        {
            await AvaUtils.SetClipboardData(this, report);
            copied.IsVisible = true;
        };

        var text = new TextBox
        {
            Text = report,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas, avares://V2pn/Assets/Fonts#Geist Mono, monospace"),
            FontSize = 12,
            MaxHeight = 380,
        };
        AutomationProperties.SetName(text, L.DiagTitle);

        var summary = new StackPanel
        {
            Margin = new Thickness(28, 18, 28, 22),
            Spacing = 12,
            Children =
            {
                new TextBlock { Classes = { "spagehint" }, Text = L.DiagLead, TextWrapping = TextWrapping.Wrap },
                text,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { copied, report_, close, copy },
                },
            },
        };
        Content = summary;
        if (ipView == null) return;
        var body = new ContentControl();
        var reportTab = new Button { Content=L.DiagTitle, Classes={ "small" } };
        var ipTab = new Button { Content=L.IpTitle, Classes={ "small" } };
        foreach (var b in new[] { reportTab, ipTab }) b.Bind(ThemeProperty,b.GetResourceObservable("V2Button"));
        void Show(bool ip)
        {
            reportTab.Classes.Set("accent",!ip);
            ipTab.Classes.Set("accent",ip);
            if (ip && body.Content is not IpInfoView) body.Content=ipView();
            if (!ip) body.Content=summary;
        }
        reportTab.Click += (_,_)=>Show(false);
        ipTab.Click += (_,_)=>Show(true);
        Content = new StackPanel { Children = {
            new StackPanel { Orientation=Orientation.Horizontal, Spacing=8, Margin=new Thickness(26,12,26,0), Children={ reportTab,ipTab } },body
        }};
        Show(startWithIp);
    }
}
