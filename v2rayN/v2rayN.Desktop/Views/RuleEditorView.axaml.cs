using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

/// <summary>
/// One rule of a set, edited in place in the rule-sets window. Same rows and logic as v2rayN's rule
/// window; the window around it supplies Save and Cancel.
/// </summary>
public partial class RuleEditorView : ReactiveUserControl<RoutingRuleDetailsViewModel>
{
<<<<<<< HEAD:v2rayN/v2rayN.Desktop/Views/RuleEditorView.axaml.cs
    // The plain "what to do" choice writes one of these into the outbound tag; any other tag
    // (a server name, a custom outbound) leaves it unselected and lives in the advanced row.
    private static readonly string[] ActionTags = [Global.ProxyTag, Global.DirectTag, Global.BlockTag];

    private bool _syncingAction;

    public RuleEditorView()
    {
        InitializeComponent();

=======
    private sealed record ConditionBlock(
        string Name,
        Border Row,
        Control ValueControl,
        Button RemoveButton,
        Func<RulesItem, bool> IsActive)
    {
        public MenuItem? MenuItem { get; set; }
    }

    private readonly List<ConditionBlock> _conditionBlocks;

    public RoutingRuleDetailsWindow()
    {
        InitializeComponent();

        _conditionBlocks =
        [
            new(ResUI.TbRuleFieldDomain, rowDomain, txtDomain, btnRemoveDomain, r => r.Domain is { Count: > 0 }),
            new(ResUI.TbRuleFieldIp, rowIp, txtIP, btnRemoveIp, r => r.Ip is { Count: > 0 }),
            new(ResUI.TbRuleFieldPort, rowPort, txtPort, btnRemovePort, r => r.Port.IsNotEmpty()),
            new(ResUI.TbRuleFieldNetwork, rowNetwork, cmbNetwork, btnRemoveNetwork, r => r.Network.IsNotEmpty()),
            new(ResUI.TbRuleFieldProtocol, rowProtocol, clbProtocol, btnRemoveProtocol, r => r.Protocol is { Count: > 0 }),
            new(ResUI.TbRuleFieldInboundTag, rowInboundTag, clbInboundTag, btnRemoveInboundTag, r => r.InboundTag is { Count: > 0 }),
            new(ResUI.TbRuleFieldProcess, rowProcess, txtProcess, btnRemoveProcess, r => r.Process is { Count: > 0 }),
        ];

        foreach (var block in _conditionBlocks)
        {
            block.RemoveButton.Click += (_, _) => RemoveCondition(block);
        }
        btnAddCondition.Flyout = BuildAddConditionFlyout();

        Loaded += Window_Loaded;
        btnCancel.Click += (_, _) => Close();
>>>>>>> 21d85c4c (V2pn: v2rayN 8.0.6 (2951b216)):v2rayN/v2rayN.Desktop/Views/RoutingRuleDetailsWindow.axaml.cs
        clbProtocol.SelectionChanged += ClbProtocol_SelectionChanged;
        clbInboundTag.SelectionChanged += ClbInboundTag_SelectionChanged;
        lstAction.SelectionChanged += LstAction_SelectionChanged;
        cmbOutboundTag.GetObservable(ComboBox.TextProperty).Subscribe(SyncAction);
        SettingsKit.InstallMoreFields(this, btnMoreFields, HasExtras);
        Loaded += (_, _) => SettingsKit.FollowTitles(this);

        cmbOutboundTag.ItemsSource = Global.OutboundTags;
        clbProtocol.ItemsSource = Global.RuleProtocols;
        clbInboundTag.ItemsSource = Global.InboundTags;
        cmbNetwork.ItemsSource = Global.RuleNetworks;
        cmbRuleType.ItemsSource = Utils.GetEnumNames<ERuleType>().AppendEmpty();

        this.WhenActivated(disposables =>
        {
            this.WhenAnyValue(v => v.ViewModel.SelectedSource)
                .KeepNotNull()
                .Subscribe(InitializeData)
                .DisposeWith(disposables);

            this.Bind(ViewModel, vm => vm.OutboundTag, v => v.cmbOutboundTag.Text).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.Remarks, v => v.txtRemarks.Text).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.Port, v => v.txtPort.Text).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.Network, v => v.cmbNetwork.SelectedValue).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.Enabled, v => v.togEnabled.IsChecked).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.Domain, v => v.txtDomain.Text).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.IP, v => v.txtIP.Text).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.Process, v => v.txtProcess.Text).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.AutoSort, v => v.chkAutoSort.IsChecked).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.RuleType, v => v.cmbRuleType.SelectedValue).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.SelectProfileCmd, v => v.btnSelectProfile).DisposeWith(disposables);
        });
    }

<<<<<<< HEAD:v2rayN/v2rayN.Desktop/Views/RuleEditorView.axaml.cs
    /// <summary>The field to type in first: the sites list (the name sits behind "Show more fields").</summary>
    public void FocusFirstField() => txtDomain.Focus();
=======
    private MenuFlyout BuildAddConditionFlyout()
    {
        var flyout = new MenuFlyout();
        foreach (var block in _conditionBlocks)
        {
            var menuItem = new MenuItem { Header = block.Name };
            menuItem.Click += (_, _) => AddCondition(block);
            block.MenuItem = menuItem;
            flyout.Items.Add(menuItem);
        }

        var allItem = new MenuItem { Header = ResUI.TbRuleFieldAll };
        allItem.Click += (_, _) =>
        {
            foreach (var block in _conditionBlocks)
            {
                block.Row.IsVisible = true;
            }
            RefreshLayout();
        };
        flyout.Items.Add(new Separator());
        flyout.Items.Add(allItem);
        return flyout;
    }
>>>>>>> 21d85c4c (V2pn: v2rayN 8.0.6 (2951b216)):v2rayN/v2rayN.Desktop/Views/RoutingRuleDetailsWindow.axaml.cs

    private void InitializeData(RulesItem rulesItem)
    {
        clbProtocol.SelectedItems?.Clear();
        rulesItem.Protocol?.ForEach(it => clbProtocol.SelectedItems?.Add(it));

        clbInboundTag.SelectedItems?.Clear();
        rulesItem.InboundTag?.ForEach(it => clbInboundTag.SelectedItems?.Add(it));

        foreach (var block in _conditionBlocks)
        {
            block.Row.IsVisible = block.IsActive(rulesItem);
        }
<<<<<<< HEAD:v2rayN/v2rayN.Desktop/Views/RuleEditorView.axaml.cs
        rulesItem.Protocol?.ForEach(it => clbProtocol?.SelectedItems?.Add(it));
        rulesItem.InboundTag?.ForEach(it => clbInboundTag?.SelectedItems?.Add(it));
=======
        RefreshLayout();
    }

    private void AddCondition(ConditionBlock block)
    {
        block.Row.IsVisible = true;
        RefreshLayout();
        Dispatcher.UIThread.Post(() => block.ValueControl.Focus(), DispatcherPriority.Input);
    }

    private void RemoveCondition(ConditionBlock block)
    {
        switch (block.ValueControl)
        {
            case TextBox textBox:
                textBox.Text = string.Empty;
                break;
            case ComboBox comboBox:
                comboBox.SelectedValue = null;
                break;
            case ListBox listBox:
                listBox.SelectedItems?.Clear();
                break;
        }
        block.Row.IsVisible = false;
        RefreshLayout();
    }

    private void RefreshLayout()
    {
        var visibleCount = _conditionBlocks.Count(block => block.Row.IsVisible);
        foreach (var block in _conditionBlocks)
        {
            block.MenuItem?.IsEnabled = !block.Row.IsVisible;
        }
        pnlEmptyConditions.IsVisible = visibleCount == 0;
        btnAddCondition.IsEnabled = visibleCount < _conditionBlocks.Count;
>>>>>>> 21d85c4c (V2pn: v2rayN 8.0.6 (2951b216)):v2rayN/v2rayN.Desktop/Views/RoutingRuleDetailsWindow.axaml.cs
    }

    private static bool IsPlainAction(string? tag) => ActionTags.Contains(tag ?? string.Empty, StringComparer.Ordinal);

    private void SyncAction(string? tag)
    {
        _syncingAction = true;
        lstAction.SelectedIndex = Array.IndexOf(ActionTags, tag ?? string.Empty);
        _syncingAction = false;
    }

    private void LstAction_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncingAction || lstAction.SelectedIndex < 0)
        {
            return;
        }
        cmbOutboundTag.Text = ActionTags[lstAction.SelectedIndex];
    }

    private bool HasExtras()
    {
        var customOutbound = cmbOutboundTag.Text.IsNotEmpty() && !IsPlainAction(cmbOutboundTag.Text);
        return SettingsKit.AnySet(customOutbound, txtPort.Text, cmbNetwork.SelectedValue as string, cmbRuleType.SelectedValue as string,
            clbProtocol.SelectedItems?.Count ?? 0, clbInboundTag.SelectedItems?.Count ?? 0);
    }

    private void ClbProtocol_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is { } viewModel)
        {
            viewModel.ProtocolItems = clbProtocol.SelectedItems.Cast<string>().ToList();
        }
    }

    private void ClbInboundTag_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is { } viewModel)
        {
            viewModel.InboundTagItems = clbInboundTag.SelectedItems.Cast<string>().ToList();
        }
    }

    private void linkRuleobjectDoc_Click(object? sender, RoutedEventArgs e)
    {
        ExternalLink.Open("https://xtls.github.io/config/routing.html#ruleobject");
    }
}
