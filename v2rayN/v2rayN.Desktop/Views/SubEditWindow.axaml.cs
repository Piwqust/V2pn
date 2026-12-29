using v2rayN.Desktop.Base;

namespace v2rayN.Desktop.Views;

/// <summary>A subscription on its own, opened from the server list; the form itself is <see cref="SubEditView"/>.</summary>
public partial class SubEditWindow : WindowBase<SubEditViewModel>
{
    public SubEditWindow()
    {
        InitializeComponent();
        btnCancel.Click += (s, e) => Close();
        Closing += (_, e) =>
        {
            if (!btnSave.IsEnabled)
            {
                e.Cancel = true;
            }
        };
        btnSave.Click += async (_, _) =>
        {
            btnSave.IsEnabled = btnCancel.IsEnabled = form.IsEnabled = false;
            bool saved;
            try
            {
                saved = await form.SaveAsync();
            }
            finally
            {
                btnSave.IsEnabled = btnCancel.IsEnabled = form.IsEnabled = true;
            }
            if (saved)
            {
                Close(true);
            }
        };
        Loaded += (_, _) =>
        {
            if (form.IsNew)
            {
                Title = L.NewSubscription;
                btnSave.Content = L.AddServer;
            }
        };
        this.WhenAnyValue(v => v.ViewModel).Subscribe(vm => form.ViewModel = vm);
    }
}
