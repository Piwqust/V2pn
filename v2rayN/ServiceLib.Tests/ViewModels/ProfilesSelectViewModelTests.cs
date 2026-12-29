using ReactiveUI.Builder;
using ServiceLib.ViewModels;

namespace ServiceLib.Tests.ViewModels;

[NotInParallel]
public class ProfilesSelectViewModelTests
{
    static ProfilesSelectViewModelTests()
    {
        RxAppBuilder.CreateReactiveUIBuilder().WithCoreServices().BuildApp();
    }

    [Test]
    public async Task EarlierSearchFinishingLastCannotReplaceNewResults()
    {
        var old = new TaskCompletionSource<List<ProfileItemModel>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new ProfilesSelectViewModel((_, filter) => filter == "a"
            ? old.Task
            : Task.FromResult<List<ProfileItemModel>>([new() { IndexId = filter }]));

        vm.ServerFilter = "a";
        var first = vm.RefreshServers();
        vm.ServerFilter = "ab";
        await vm.RefreshServers();
        old.SetResult([new() { IndexId = "a" }]);
        await first;

        await vm.ProfileItems.Single().IndexId.Should().BeEqualTo("ab");
        await vm.SelectedProfile.IndexId.Should().BeEqualTo("ab");
        await vm.CanOk().Should().BeEqualTo(true);
    }

    [Test]
    public async Task EnterCannotAcceptOldServerWhileTypingOrAfterEmptySearch()
    {
        var vm = new ProfilesSelectViewModel((_, filter) => Task.FromResult<List<ProfileItemModel>>(
            filter.Length == 0 ? [new() { IndexId = "old" }] : []));
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;
        await vm.RefreshServers();
        await vm.CanOk().Should().BeEqualTo(true);

        vm.ServerFilter = "absent";
        await vm.SelectFinish().Should().BeEqualTo(false);
        await vm.RefreshServers();
        await vm.ProfileItems.Count.Should().BeEqualTo(0);
        await vm.SelectFinish().Should().BeEqualTo(false);
        await closed.Should().BeEqualTo(false);
    }

    [Test]
    public async Task MultiSelectKeepsTicksOutsideResultsButRequiresAtLeastOne()
    {
        var vm = new ProfilesSelectViewModel((_, _) => Task.FromResult<List<ProfileItemModel>>([]))
        {
            MultiSelect = true,
            SelectedProfiles = [new() { IndexId = "other-subscription" }],
        };
        await vm.RefreshServers();
        await vm.CanOk().Should().BeEqualTo(true);
        vm.SelectedProfiles.Clear();
        await vm.SelectFinish().Should().BeEqualTo(false);
    }
}
