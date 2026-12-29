namespace v2rayN.Views;

public partial class BackupAndRestoreView
{
    public BackupAndRestoreView()
    {
        InitializeComponent();
        menuLocalBackup.Click += MenuLocalBackup_Click;
        menuLocalRestore.Click += MenuLocalRestore_Click;

        this.WhenActivated(disposables =>
        {
            if (ViewModel != null)
                ViewModel.ConfirmRestore = () => Task.FromResult(UI.ShowYesNo(
                    System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"
                        ? "Восстановить профиль из архива? V2pn сохранит копию и перезапустится. Связь прервётся. Настройки LAN и WebDAV останутся текущими."
                        : "Restore the profile? V2pn will back up the current profile and restart, interrupting connections. LAN and WebDAV settings will stay in place.") == MessageBoxResult.Yes);
            this.Bind(ViewModel, vm => vm.OperationMsg, v => v.txtMsg.Text).DisposeWith(disposables);

            this.Bind(ViewModel, vm => vm.Url, v => v.txtWebDavUrl.Text).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.UserName, v => v.txtWebDavUserName.Text).DisposeWith(disposables);
            // WPF PasswordBox.Password is not a dependency property.
            this.WhenAnyValue(v => v.ViewModel.Password)
                .Subscribe(password =>
                {
                    if (txtWebDavPassword.Password != (password ?? string.Empty))
                        txtWebDavPassword.Password = password ?? string.Empty;
                })
                .DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.DirName, v => v.txtWebDavDirName.Text).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.WebDavCheckCmd, v => v.menuWebDavCheck).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.RemoteBackupCmd, v => v.menuRemoteBackup).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RemoteRestoreCmd, v => v.menuRemoteRestore).DisposeWith(disposables);
        });
    }

    private void WebDavPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && sender is System.Windows.Controls.PasswordBox box &&
            (vm.Password ?? string.Empty) != box.Password)
            vm.Password = box.Password;
    }

    private async void MenuLocalBackup_Click(object sender, RoutedEventArgs e)
    {
        if (UI.SaveFileDialog(out var fileName, "Zip|*.zip") != true)
        {
            return;
        }
        if (ViewModel != null) await ViewModel.LocalBackup(fileName);
    }

    private async void MenuLocalRestore_Click(object sender, RoutedEventArgs e)
    {
        if (UI.OpenFileDialog(out var fileName, "Zip|*.zip|All|*.*") != true)
        {
            return;
        }
        if (ViewModel != null) await ViewModel.LocalRestore(fileName);
    }
}
