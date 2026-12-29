using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

/// <summary>V2pn: what a question is about, shown as a card between the question and its explanation.</summary>
public sealed record DialogCard(string Title, string? Subtitle = null, string Icon = "SemiIconLink");

/// <summary>V2pn: the kind of question, shown as the tone of the dialog's header and its badge.</summary>
public enum DialogTone
{
    Question,
    Info,
    Danger,
}

public partial class MessageBoxDialog : Window
{
    public MessageBoxDialog()
        : this(string.Empty, string.Empty)
    {
    }

    // The drawn edge goes round the content as XAML assigns it (Common/DialogFrame.cs).
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ContentProperty)
        {
            DialogFrame.WrapBare(this);
        }
    }

    public MessageBoxDialog(string caption, string message, string? yes = null, bool danger = false, string? no = null,
        DialogTone? tone = null, string? icon = null, DialogCard? card = null)
    {
        InitializeComponent();
        Classes.Add("dialog");
        DialogChrome.Attach(this);
        OffscreenMode.Attach(this);

        if (Design.IsDesignMode)
        {
            caption = "Design Caption";
            message = "Design question?\n\nDesign explanation.";
        }

        Title = caption;
        // V2pn's drawn edge without a title bar: the header is the title bar (DialogFrame.ApplyBare). Where the system
        // keeps its frame, its close button is the window's.
        btnClose.IsVisible = DialogFrame.ApplyBare(this);
        // V2pn: the question is the header and the rest its quieter explanation below. A choice dialog whose text
        // asks nothing (the question is its caption) heads with the caption. Text that asks nothing at all heads
        // the dialog whole, in a lighter weight when it runs long.
        var (head, body) = Split(message);
        if (head == null && no.IsNotEmpty() && caption.IsNotEmpty())
        {
            head = caption;
        }
        if (head == null)
        {
            (head, body) = (body, string.Empty);
            if (head.Length > 90)
            {
                txtHead.FontSize = 14;
                txtHead.FontWeight = FontWeight.Medium;
            }
        }
        txtHead.Text = head;
        txtMessage.Text = body;
        txtMessage.IsVisible = body.IsNotEmpty();
        details.IsVisible = body.IsNotEmpty() || card != null;

        var kind = tone ?? (danger ? DialogTone.Danger : DialogTone.Question);
        header.Classes.Set("info", kind == DialogTone.Info);
        header.Classes.Set("danger", kind == DialogTone.Danger);
        var iconKey = icon ?? kind switch
        {
            DialogTone.Danger => "SemiIconDeleteStroked",
            DialogTone.Info => "SemiIconInfoCircle",
            _ => "SemiIconHelpCircleStroked",
        };
        if (this.TryFindResource(iconKey, out var geometry) && geometry is Geometry g)
        {
            badgeIcon.Data = g;
        }

        if (card != null)
        {
            cardBox.IsVisible = true;
            cardTitle.Text = card.Title;
            cardSubtitle.Text = card.Subtitle;
            cardSubtitle.IsVisible = card.Subtitle.IsNotEmpty();
            if (this.TryFindResource(card.Icon, out var cardGeometry) && cardGeometry is Geometry cg)
            {
                cardIcon.Data = cg;
            }
        }

        // V2pn: the button says what happens ("Delete", "Quit"), not a generic "Confirm".
        if (yes.IsNotEmpty())
        {
            btnYes.Content = yes;
        }
        // A destructive answer or an unencrypted download must be chosen deliberately.
        if (danger || kind == DialogTone.Danger)
        {
            btnYes.Classes.Add("danger");
            btnYes.IsDefault = false;
        }

        // A named second answer is a choice, not a cancel: Esc and the close button answer neither (None).
        if (no.IsNotEmpty())
        {
            btnNo.Content = no;
            btnNo.IsCancel = false;
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Close(ButtonResult.None);
                }
            };
        }

        foreach (var answer in new[] { btnYes, btnNo })
        {
            if (answer.Content is string label)
            {
                answer.Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, MaxWidth = 270 };
                Avalonia.Automation.AutomationProperties.SetName(answer, label);
            }
        }
        Opened += (_, _) =>
        {
            if ((Screens.ScreenFromWindow(Owner as Window ?? this) ?? Screens.Primary) is not { } screen) return;
            var (scale, area) = OffscreenMode.WorkArea(screen);
            MaxHeight = Math.Max(1, Math.Floor(area.Height / scale) - 32);
        };
        btnYes.Click += BtnYes_Click;
        btnNo.Click += BtnNo_Click;
        // The header's close answers as Esc does: No to a plain question, neither to a choice.
        btnClose.Click += (_, _) => Close(no.IsNotEmpty() ? ButtonResult.None : ButtonResult.No);

        if (Motion.Enabled)
        {
            root.Opacity = 0;
        }
        Opened += MessageBoxDialog_Opened;

        CanMinimize = false;
    }

    /// <summary>
    /// Splits a question into its headline and explanation: the text before a blank line, or else the sentence
    /// that asks (ends with "?"), with the other sentences as the explanation. No question: no headline.
    /// </summary>
    internal static (string? Head, string Body) Split(string message)
    {
        var text = (message ?? string.Empty).ReplaceLineEndings("\n").Trim();
        var gap = text.IndexOf("\n\n", StringComparison.Ordinal);
        if (gap > 0)
        {
            return (text[..gap].Trim(), text[(gap + 2)..].Trim());
        }
        var ask = text.IndexOf('?');
        if (ask < 0 || text.Contains('\n'))
        {
            return (null, text);
        }
        // The asking sentence starts after the last sentence end before its "?".
        var start = 0;
        for (var i = ask - 1; i > 0; i--)
        {
            if (text[i] == ' ' && text[i - 1] is '.' or '!' or ':')
            {
                start = i + 1;
                break;
            }
        }
        var head = text[start..(ask + 1)].Trim();
        // Each side trimmed first: the sentence before the question ends with the space before it.
        var body = (text[..start].Trim() + " " + text[(ask + 1)..].Trim()).Trim();
        return (head, body);
    }

    internal Task<ButtonResult> ShowOver(Window owner)
    {
        // This bare dialog does not inherit WindowBase's work-area limits. Keep both answers within reach,
        // even on a laptop with large display scaling or a very long translated question.
        if ((owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary) is { } screen)
        {
            var scale = screen.Scaling > 0 ? screen.Scaling : 1;
            MaxHeight = Math.Max(1, screen.WorkingArea.Height / scale - 32);
        }
        return ShowDialog<ButtonResult>(owner);
    }

    private void MessageBoxDialog_Opened(object? sender, EventArgs e)
    {
        _ = Motion.Enter(root);

        // Cancel takes focus but not IsDefault, so it is not painted as the primary button.
        if (btnYes.Classes.Contains("danger"))
        {
            btnNo.Focus(NavigationMethod.Tab);
        }
        else
        {
            btnYes.Focus();
        }
    }

    private void BtnYes_Click(object? sender, RoutedEventArgs e)
    {
        Close(ButtonResult.Yes);
    }

    private void BtnNo_Click(object? sender, RoutedEventArgs e)
    {
        Close(ButtonResult.No);
    }
}
