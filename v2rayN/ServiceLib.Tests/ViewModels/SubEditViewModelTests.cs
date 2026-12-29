using ReactiveUI.Builder;
using ServiceLib.ViewModels;

namespace ServiceLib.Tests.ViewModels;

[NotInParallel]
public class SubEditViewModelTests
{
    static SubEditViewModelTests()
    {
        RxAppBuilder.CreateReactiveUIBuilder().WithCoreServices().BuildApp();
    }

    [Test]
    public async Task InvalidNumbersCannotSilentlyReusePreviouslySavedValues()
    {
        var original = new SubItem { Id = "subscription", Remarks = "original", PreSocksPort = 10808, AutoUpdateInterval = 30 };
        SubItem? written = null;
        var vm = new SubEditViewModel(original, (item, _) =>
        {
            written = item;
            return Task.FromResult(0);
        });
        var renamed = false;
        vm.PropertyChanged += (_, e) => renamed |= e.PropertyName == nameof(vm.Remarks);
        vm.Remarks = "suggested";
        await renamed.Should().BeTrue();
        vm.PreSocksPortText = "65536";
        await (await vm.TrySaveAsync()).Should().BeFalse();
        vm.PreSocksPortText = "";
        vm.AutoUpdateIntervalText = "-1";
        await (await vm.TrySaveAsync()).Should().BeFalse();
        vm.AutoUpdateIntervalText = "90";
        vm.SortText = "5oops";
        await (await vm.TrySaveAsync()).Should().BeFalse();
        await (written == null).Should().BeTrue();
        vm.SortText = "-5";
        await (await vm.TrySaveAsync()).Should().BeTrue();
        await written!.Sort.Should().BeEqualTo(-5);
        await written.AutoUpdateInterval.Should().BeEqualTo(90);
        await written.PreSocksPort.Should().BeNull();
        await original.PreSocksPort.Should().BeEqualTo(10808);
        await original.Remarks.Should().BeEqualTo("original");
    }

    [Test]
    public async Task InvalidSubscriptionCannotApplyProviderChoices()
    {
        foreach (var item in new SubItem[]
        {
            new() { Remarks = "Invalid address", Url = "not a URL" },
            new() { Remarks = "Invalid headers", RequestHeaders = "[]" },
            new() { Remarks = string.Empty },
        })
        {
            var vm = new SubEditViewModel(item, (_, _) => throw new InvalidOperationException("Unexpected database write"));
            var saved = await vm.TrySaveAsync(new(ProviderRules: true));
            await saved.Should().BeEqualTo(false);
        }
    }

    [Test]
    public async Task FailedWriteCannotApplyProviderChoices()
    {
        var vm = new SubEditViewModel(new SubItem { Remarks = "Test" }, (draft, _) =>
        {
            draft.Id = "not-committed";
            return Task.FromResult(-1);
        });
        var saved = await vm.TrySaveAsync(new(ProviderRules: true));
        await saved.Should().BeEqualTo(false);
        await string.IsNullOrEmpty(vm.SelectedSource.Id).Should().BeTrue();
    }

    [Test]
    public async Task NavigationWaitsForTheWholeSubscriptionCommit()
    {
        var applied = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        SubscriptionChoices? choices = null;
        var writes = 0;
        var vm = new SubEditViewModel(new SubItem { Remarks = "Test" }, (draft, selection) =>
        {
            writes++;
            choices = selection;
            draft.Id = "new";
            return applied.Task;
        });
        var save = vm.TrySaveAsync(new(ProviderRules: true));
        await save.IsCompleted.Should().BeEqualTo(false);
        await string.IsNullOrEmpty(vm.SelectedSource.Id).Should().BeTrue();
        applied.SetResult(0);
        await (await save).Should().BeEqualTo(true);
        await writes.Should().BeEqualTo(1);
        await (choices?.ProviderRules == true).Should().BeTrue();
        await vm.SelectedSource.Id.Should().BeEqualTo("new");
    }
}
