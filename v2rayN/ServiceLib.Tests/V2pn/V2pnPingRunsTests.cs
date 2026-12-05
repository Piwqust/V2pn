namespace ServiceLib.Tests.V2pn;

public class V2pnPingRunsTests
{
    [Test]
    public async Task ARunThatReachedTheEnd_IsAFreshResult()
    {
        var runs = new V2pnPingRuns();

        await runs.Begin().Should().BeTrue();

        await runs.End(tracked: true, stopped: false).Should().BeEqualTo(false);
    }

    [Test]
    public async Task AStoppedRun_IsNot_AndTheNextOneStartsClean()
    {
        var runs = new V2pnPingRuns();
        runs.Begin();
        await runs.End(tracked: true, stopped: true).Should().BeEqualTo(true);

        await runs.Begin().Should().BeTrue();
        await runs.End(tracked: true, stopped: false).Should().BeEqualTo(false);
    }

    [Test]
    public async Task OneServerPingedMeanwhile_LeavesTheListsRunOnScreen()
    {
        var runs = new V2pnPingRuns();
        runs.Begin();

        await runs.End(tracked: false, stopped: false).Should().BeNull();

        await runs.End(tracked: true, stopped: false).Should().BeEqualTo(false);
        // With no list being pinged, a single ping ends on its own word.
        await runs.End(tracked: false, stopped: false).Should().BeEqualTo(false);
    }

    [Test]
    public async Task TwoLists_EndWithTheLastOne_AndOneStoppedMakesThemPartial()
    {
        var runs = new V2pnPingRuns();
        await runs.Begin().Should().BeTrue();
        await runs.Begin().Should().BeFalse();

        await runs.End(tracked: true, stopped: true).Should().BeNull();

        await runs.End(tracked: true, stopped: false).Should().BeEqualTo(true);
    }
}
