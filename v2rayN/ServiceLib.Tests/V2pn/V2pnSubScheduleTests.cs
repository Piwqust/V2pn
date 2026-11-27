namespace ServiceLib.Tests.V2pn;

/// <summary>When the schedule updates a subscription, and how soon it tries again after a failure.</summary>
public class V2pnSubScheduleTests
{
    private const long Now = 1_800_000_000;
    private const long Minute = 60;
    private const long Hour = 60 * Minute;

    // Updated once a day; the last list came ago seconds before Now.
    private static SubItem Sub(long ago, int everyMinutes = 24 * 60, bool enabled = true, string url = "https://example.com/sub") =>
        new() { Id = "s", Url = url, Enabled = enabled, AutoUpdateInterval = everyMinutes, UpdateTime = Now - ago };

    private static SubInfoItem Attempt(long ago, EV2pnSubUpdateResult result, int failedInRow) =>
        new() { Id = "s", LastAttemptTime = Now - ago, LastResult = result, FailedInRow = failedInRow };

    private static bool Due(SubItem sub, SubInfoItem? info = null, long scheduled = 0) => V2pnSubSchedule.IsDue(sub, info, scheduled, Now);

    [Test]
    public async Task AfterSuccess_TheUsualIntervalPasses()
    {
        await Due(Sub(23 * Hour), Attempt(23 * Hour, EV2pnSubUpdateResult.Ok, 0)).Should().BeFalse();
        await Due(Sub(24 * Hour), Attempt(24 * Hour, EV2pnSubUpdateResult.Ok, 0)).Should().BeTrue();
        // A subscription V2pn has never updated is due at once.
        await Due(new SubItem { Id = "s", Url = "https://example.com/sub", AutoUpdateInterval = 60 }).Should().BeTrue();
    }

    [Test]
    public async Task AFailure_IsTriedAgainAfterAQuarterOfAnHour_ThenAnHour_ThenTheInterval()
    {
        var stale = Sub(25 * Hour);

        await Due(stale, Attempt(14 * Minute, EV2pnSubUpdateResult.Unreachable, 1)).Should().BeFalse();
        await Due(stale, Attempt(15 * Minute, EV2pnSubUpdateResult.Unreachable, 1)).Should().BeTrue();
        await Due(stale, Attempt(59 * Minute, EV2pnSubUpdateResult.Empty, 2)).Should().BeFalse();
        await Due(stale, Attempt(Hour, EV2pnSubUpdateResult.Empty, 2)).Should().BeTrue();
        await Due(stale, Attempt(23 * Hour, EV2pnSubUpdateResult.Invalid, 3)).Should().BeFalse();
        await Due(stale, Attempt(24 * Hour, EV2pnSubUpdateResult.Invalid, 3)).Should().BeTrue();
        // A failure recorded by an older V2pn counts as the first.
        await Due(stale, Attempt(15 * Minute, EV2pnSubUpdateResult.Failed, 0)).Should().BeTrue();
    }

    [Test]
    public async Task AFailedClickAfterAFreshList_IsRetriedToo()
    {
        // The list is an hour old; the person pressed Update 20 minutes ago and it failed.
        await Due(Sub(Hour), Attempt(20 * Minute, EV2pnSubUpdateResult.Unreachable, 1)).Should().BeTrue();
        // A failure older than the newest list says nothing any more.
        await Due(Sub(Hour), Attempt(2 * Hour, EV2pnSubUpdateResult.Unreachable, 1)).Should().BeFalse();
    }

    [Test]
    public async Task AShortInterval_IsNeverStretchedByTheRetries()
    {
        var often = Sub(Hour, everyMinutes: 5);

        await Due(often, Attempt(5 * Minute, EV2pnSubUpdateResult.Unreachable, 1)).Should().BeTrue();
        await Due(often, Attempt(4 * Minute, EV2pnSubUpdateResult.Unreachable, 2)).Should().BeFalse();
    }

    [Test]
    public async Task AnAttemptThatLeftNoRecord_IsNotRepeatedEveryMinute()
    {
        await Due(Sub(25 * Hour), scheduled: Now - Minute).Should().BeFalse();
        await Due(Sub(25 * Hour), scheduled: Now - 25 * Hour).Should().BeTrue();
    }

    [Test]
    public async Task WhatAnUpdateWouldSkip_IsNeverDue()
    {
        await Due(Sub(99 * Hour, enabled: false)).Should().BeFalse();
        await Due(Sub(99 * Hour, everyMinutes: 0)).Should().BeFalse();
        await Due(Sub(99 * Hour, url: "")).Should().BeFalse();
        await Due(Sub(99 * Hour, url: "vless://not-a-subscription")).Should().BeFalse();
    }

    [Test]
    public async Task FailuresAreCountedUntilAListComes()
    {
        await V2pnSubSchedule.CountFailures(0, EV2pnSubUpdateResult.Unreachable).Should().BeEqualTo(1);
        await V2pnSubSchedule.CountFailures(1, EV2pnSubUpdateResult.Empty).Should().BeEqualTo(2);
        await V2pnSubSchedule.CountFailures(5, EV2pnSubUpdateResult.Ok).Should().BeEqualTo(0);
    }
}
