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
