using ReactiveUI.Builder;
using ServiceLib.ViewModels;

namespace ServiceLib.Tests.ViewModels;

[NotInParallel]
public class BackupAndRestoreViewModelTests
{
    static BackupAndRestoreViewModelTests()
    {
        RxAppBuilder.CreateReactiveUIBuilder().WithCoreServices().BuildApp();
    }

    [Test]
    public async Task OnlyTheVerifiedSnapshotIsCommittedAndFurtherEditsStayLocal()
    {
        var settings = new Config { WebDavItem = new() { Url = "https://old.invalid/" } };
        var vm = new BackupAndRestoreViewModel(settings)
        {
            Url = " https://new.invalid/ ", UserName = "demo", Password = " fake password ", DirName = " archive "
        };
        var started = vm.Snapshot();
        await vm.VerifyAndSaveAsync(async draft =>
        {
            await settings.WebDavItem.Url.Should().BeEqualTo("https://old.invalid/");
            await draft.Url.Should().BeEqualTo("https://new.invalid/");
            await draft.Password.Should().BeEqualTo(" fake password ");
            await draft.DirName.Should().BeEqualTo("archive");
            vm.Url = "https://later.invalid/";
            return null;
        }, () => Task.FromResult(0));
        vm.Password = "another-password";
        await settings.WebDavItem.Url.Should().BeEqualTo("https://new.invalid/");
        await settings.WebDavItem.Password.Should().BeEqualTo(" fake password ");
        await vm.Snapshot().Url.Should().BeEqualTo("https://later.invalid/");
        await started.Url.Should().BeEqualTo("https://new.invalid/");
    }

    [Test]
    public async Task FailedCheckOrWritePreservesTheLastWorkingAccount()
    {
        var previous = new WebDavItem { Url = "https://old.invalid/" };
        var settings = new Config { WebDavItem = previous };
        var vm = new BackupAndRestoreViewModel(settings) { Url = "https://new.invalid/" };
        await vm.VerifyAndSaveAsync(_ => Task.FromResult<string?>("simulated failure"),
            () => throw new InvalidOperationException("No write expected"));
        await vm.OperationMsg.Should().BeEqualTo("simulated failure");
        await ReferenceEquals(previous, settings.WebDavItem).Should().BeTrue();
        await vm.VerifyAndSaveAsync(_ => Task.FromResult<string?>(null), () => Task.FromResult(-1));
        await ReferenceEquals(previous, settings.WebDavItem).Should().BeTrue();
        await vm.OperationMsg.Should().BeEqualTo(ResUI.OperationFailed);
    }
}
