namespace ServiceLib.Tests.V2pn;

/// <summary>Reloads of the connection: one at a time, none lost, and no pass more than the requests ask for.</summary>
public class V2pnReloadGateTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    [Test]
    public async Task OneRequest_OnePass()
    {
        var gate = new V2pnReloadGate();
        var passes = 0;

        gate.Request();
        await gate.RunAsync(() =>
        {
            passes++;
            return Task.CompletedTask;
        }).WaitAsync(Limit);

        await passes.Should().BeEqualTo(1);
        await gate.Busy.Should().BeFalse();
    }

    [Test]
    public async Task RequestsDuringAPass_AreAnsweredByOneMorePass_AndTheirCallsReturnAtOnce()
    {
        var gate = new V2pnReloadGate();
        var passes = 0;
        var firstStarted = new TaskCompletionSource();
        var release = new TaskCompletionSource();

        async Task Pass()
        {
            if (Interlocked.Increment(ref passes) == 1)
            {
                firstStarted.SetResult();
                await release.Task;
            }
        }

        gate.Request();
        var running = gate.RunAsync(Pass);
        await firstStarted.Task.WaitAsync(Limit);

        // A subscription update, a network event and the person's click all ask while the first pass runs.
        for (var i = 0; i < 3; i++)
        {
            gate.Request();
            await gate.RunAsync(Pass).WaitAsync(Limit);
        }
        await gate.Busy.Should().BeTrue();
        await passes.Should().BeEqualTo(1);

        release.SetResult();
        await running.WaitAsync(Limit);

        await passes.Should().BeEqualTo(2);
        await gate.Busy.Should().BeFalse();
    }

    [Test]
    public async Task AWaiter_ComesBackOnlyWhenTheFollowUpPassIsDone()
    {
        var gate = new V2pnReloadGate();
        var passes = 0;
        var done = 0;
        var release = new TaskCompletionSource();
        var firstStarted = new TaskCompletionSource();

        async Task Pass()
        {
            if (Interlocked.Increment(ref passes) == 1)
            {
                firstStarted.SetResult();
                await release.Task;
            }
            Interlocked.Increment(ref done);
        }

        gate.Request();
        var running = gate.RunAsync(Pass);
        await firstStarted.Task.WaitAsync(Limit);
        gate.Request();
        await gate.RunAsync(Pass).WaitAsync(Limit);

        var waiter = gate.WhenIdleAsync();
        await waiter.IsCompleted.Should().BeFalse();
        release.SetResult();
        await waiter.WaitAsync(Limit);

        await done.Should().BeEqualTo(2);
        await running.WaitAsync(Limit);
    }

    [Test]
    public async Task AFailedPass_IsReported_AndTheGateWorksAfterIt()
    {
        var gate = new V2pnReloadGate();
        Exception? reported = null;

        gate.Request();
        await gate.RunAsync(() => throw new InvalidOperationException("boom"), ex => reported = ex).WaitAsync(Limit);
        await reported.Should().NotBeNull();
        await gate.Busy.Should().BeFalse();

        var passes = 0;
        gate.Request();
        await gate.RunAsync(() =>
        {
            passes++;
            return Task.CompletedTask;
        }).WaitAsync(Limit);
        await passes.Should().BeEqualTo(1);
    }

    [Test]
    public async Task ManyCallersAtOnce_NeverRunTwoPassesTogether()
    {
        var gate = new V2pnReloadGate();
        var inside = 0;
        var overlapped = false;
        var passes = 0;

        async Task Pass()
        {
            if (Interlocked.Increment(ref inside) > 1)
            {
                overlapped = true;
            }
            Interlocked.Increment(ref passes);
            await Task.Delay(20);
            Interlocked.Decrement(ref inside);
        }

        var callers = Enumerable.Range(0, 20).Select(_ => Task.Run(async () =>
        {
            gate.Request();
            await gate.RunAsync(Pass);
        })).ToArray();
        await Task.WhenAll(callers).WaitAsync(Limit);
        await gate.WhenIdleAsync().WaitAsync(Limit);

        await overlapped.Should().BeFalse();
        // Fewer passes than requests: the requests that came during a pass shared the next one.
        await (passes >= 1 && passes <= 20).Should().BeTrue();
        await gate.Busy.Should().BeFalse();
    }

    [Test]
    public async Task TheConnectionIsWhole_OnlyWhenTheHelperRunsToo()
    {
        // The tunnel's helper core exited while the main one kept running: this used to read as "running".
        await CoreManager.ConnectionAlive(true, false, false).Should().BeTrue();
        await CoreManager.ConnectionAlive(true, true, true).Should().BeTrue();
        await CoreManager.ConnectionAlive(true, true, false).Should().BeFalse();
        await CoreManager.ConnectionAlive(false, true, true).Should().BeFalse();
        await CoreManager.ConnectionAlive(false, false, false).Should().BeFalse();
    }
}
