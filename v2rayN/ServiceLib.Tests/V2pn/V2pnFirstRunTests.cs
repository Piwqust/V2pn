namespace ServiceLib.Tests.V2pn;

public class V2pnFirstRunTests
{
    [Test]
    public async Task EmptyInstallStartsAtImportEvenAfterInterruptedSetup()
    {
        foreach (var step in new[] { -1, 0, 1, 2, 3, 4, 99 })
        {
            await V2pnFirstRun.Resume(step, false).GetValueOrDefault().Should().BeEqualTo(EV2pnFirstRunStep.Servers);
        }
    }

    [Test]
    public async Task ExistingUsersSkipSetupButOptionalStepsKeepTheirSavedIndices()
    {
        await V2pnFirstRun.Resume(0, true).HasValue.Should().BeFalse();
        await V2pnFirstRun.Resume(1, true).GetValueOrDefault().Should().BeEqualTo(EV2pnFirstRunStep.Servers);
        await V2pnFirstRun.Resume(2, true).GetValueOrDefault().Should().BeEqualTo(EV2pnFirstRunStep.Route);
        await V2pnFirstRun.Resume(3, true).GetValueOrDefault().Should().BeEqualTo(EV2pnFirstRunStep.Mode);
        await V2pnFirstRun.Resume(4, true).GetValueOrDefault().Should().BeEqualTo(EV2pnFirstRunStep.Done);
    }

    [Test]
    public async Task ImportDoesNotOfferConnectUntilResultsAreReady()
    {
        await V2pnFirstRun.CanConnect(0, false).Should().BeFalse();
        await V2pnFirstRun.CanConnect(1, true).Should().BeFalse();
        await V2pnFirstRun.CanConnect(1, false).Should().BeTrue();
    }
}
