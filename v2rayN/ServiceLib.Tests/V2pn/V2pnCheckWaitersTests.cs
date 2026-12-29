namespace ServiceLib.Tests.V2pn;

public class V2pnCheckWaitersTests
{
    private static readonly AvailabilityCheckResult Ok = new(AvailabilityState.Available, 10);
    private static readonly AvailabilityCheckResult Failed = new(AvailabilityState.NoResponse);

    [Test]
    public async Task ASlowBackgroundFailureCannotOverwriteANewerSuccess()
    {
        var checks = new V2pnCheckWaiters<AvailabilityCheckResult>();
        var background = new TaskCompletionSource<AvailabilityCheckResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var published = new List<AvailabilityCheckResult>();
        var old = checks.RunLatestAsync(() => background.Task, () => true, published.Add);

        var manual = await checks.RunLatestAsync(() => Task.FromResult(Ok), () => true, published.Add);
        background.SetResult(Failed);

        await (await old).Should().BeNull();
        await manual!.State.Should().BeEqualTo(AvailabilityState.Available);
        await published.Count.Should().BeEqualTo(1);
        await published[0].State.Should().BeEqualTo(AvailabilityState.Available);
    }

    [Test]
    public async Task AStaleCheckCannotReleaseCallersWaitingForTheNewNetwork()
    {
        var checks = new V2pnCheckWaiters<AvailabilityCheckResult>();
        var background = new TaskCompletionSource<AvailabilityCheckResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = new TaskCompletionSource<AvailabilityCheckResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var published = new List<AvailabilityCheckResult>();
        var probes = 0;
        var old = checks.RunLatestAsync(() => background.Task, () => true, published.Add);
        var manual = checks.RunLatestAsync(() => ++probes == 1 ? first.Task : Task.FromResult(Ok), () => true, published.Add);
        var changed = checks.WaitAsync(TimeSpan.FromSeconds(10));
        var changedAgain = checks.WaitAsync(TimeSpan.FromSeconds(10));

        background.SetResult(Failed);
        await old;
        await changed.IsCompleted.Should().BeFalse();
        await published.Count.Should().BeEqualTo(0);
        first.SetResult(Failed);

        await (await manual)!.State.Should().BeEqualTo(AvailabilityState.Available);
        await (await changed)!.State.Should().BeEqualTo(AvailabilityState.Available);
        await (await changedAgain)!.State.Should().BeEqualTo(AvailabilityState.Available);
        await probes.Should().BeEqualTo(2);
        await published.Count.Should().BeEqualTo(1);
        await published[0].State.Should().BeEqualTo(AvailabilityState.Available);
    }

    [Test]
    public async Task ReloadReleasesWaitersAndDropsTheOldResult()
    {
        var checks = new V2pnCheckWaiters<AvailabilityCheckResult>();
        var probe = new TaskCompletionSource<AvailabilityCheckResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var published = new List<AvailabilityCheckResult>();
        var old = checks.RunLatestAsync(() => probe.Task, () => true, published.Add);
        var waiter = checks.WaitAsync(TimeSpan.FromSeconds(10));

        checks.Invalidate();
        await (await waiter).Should().BeNull();
        probe.SetResult(Failed);
        await (await old).Should().BeNull();
        await published.Count.Should().BeEqualTo(0);
    }
}
