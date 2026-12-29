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
        var vm = new SubEditViewModel(original, item =>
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
            var vm = new SubEditViewModel(item, _ => throw new InvalidOperationException("Unexpected database write"));
            var saved = await vm.TrySaveAsync(() => throw new InvalidOperationException("Unexpected provider change"));
            await saved.Should().BeEqualTo(false);
        }
    }

    [Test]
    public async Task FailedWriteCannotApplyProviderChoices()
    {
        var vm = new SubEditViewModel(new SubItem { Remarks = "Test" }, _ => Task.FromResult(-1));
        var saved = await vm.TrySaveAsync(() => throw new InvalidOperationException("Unexpected provider change"));
        await saved.Should().BeEqualTo(false);
    }

    [Test]
    public async Task NavigationWaitsForWriteThenProviderChoices()
    {
        var order = new List<string>();
        var vm = new SubEditViewModel(new SubItem { Remarks = "Test" }, _ =>
        {
            order.Add("write");
            return Task.FromResult(0);
        });
        var applied = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var save = vm.TrySaveAsync(() =>
        {
            order.Add("apply");
            return applied.Task;
        });
        await save.IsCompleted.Should().BeEqualTo(false);
        applied.SetResult(true);
        await (await save).Should().BeEqualTo(true);
        await string.Join(",", order).Should().BeEqualTo("write,apply");
    }
}
