namespace ServiceLib.Tests.V2pn;

public class V2pnNetworkWatchTests
{
    // CI machines can be slow: wait for the expected state with room to spare, not a fixed pause.
    private static async Task WaitUntil(Func<bool> done, int ms = 5000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(ms);
        while (!done() && DateTime.UtcNow < until)
        {
            await Task.Delay(20);
        }
    }

    [Test]
    public async Task ABurstOfEventsEndsInOneCheck()
    {
        var reasons = new List<string>();
        using var watch = new V2pnNetworkWatch(r => { lock (reasons) { reasons.Add(r); } return Task.CompletedTask; },
            TimeSpan.FromMilliseconds(600));

        watch.Signal("network lost");
        await Task.Delay(40);
        watch.Signal("network address changed");
        await Task.Delay(40);
        watch.Signal("network is back");
        await WaitUntil(() => { lock (reasons) { return reasons.Count > 0; } });
        await Task.Delay(300);

        await reasons.Count.Should().BeEqualTo(1);
        await reasons[0].Should().BeEqualTo("network lost");
    }

    [Test]
    public async Task EventsAfterTheQuietPeriodCheckAgain()
    {
        var count = 0;
        using var watch = new V2pnNetworkWatch(_ => { Interlocked.Increment(ref count); return Task.CompletedTask; },
            TimeSpan.FromMilliseconds(50));

        watch.Signal("a");
        await WaitUntil(() => Volatile.Read(ref count) == 1);
        watch.Signal("b");
        await WaitUntil(() => Volatile.Read(ref count) == 2);

        await count.Should().BeEqualTo(2);
    }

    [Test]
    public async Task ChecksNeverOverlap()
    {
        var running = 0;
        var overlapped = false;
        var finished = 0;
        using var watch = new V2pnNetworkWatch(async _ =>
        {
            if (Interlocked.Increment(ref running) > 1)
            {
                overlapped = true;
            }
            await Task.Delay(200);
            Interlocked.Decrement(ref running);
            Interlocked.Increment(ref finished);
        }, TimeSpan.FromMilliseconds(20));

        watch.Signal("a");
        // The second signal comes while the first check runs. A fixed pause was not enough on a busy CI machine:
        // when the first check had not started yet, both signals rightly became one check.
        await WaitUntil(() => Volatile.Read(ref running) == 1);
        watch.Signal("b");
        await WaitUntil(() => Volatile.Read(ref finished) == 2);

        await overlapped.Should().BeFalse();
        await finished.Should().BeEqualTo(2);
    }

    [Test]
    public async Task BurstsThatEndDuringACheck_ShareOneFollowUpCheck()
    {
        var reasons = new List<string>();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var watch = new V2pnNetworkWatch(async reason =>
        {
            bool first;
            lock (reasons)
            {
                reasons.Add(reason);
                first = reasons.Count == 1;
            }
            if (first)
            {
                await release.Task;
            }
        }, delay: (_, _) => Task.CompletedTask);

        var running = watch.SignalAsync("first");
        // Four bursts end while the first check runs (the adapters of a computer that woke, one after another).
        for (var i = 0; i < 4; i++)
        {
            await watch.SignalAsync($"burst {i}");
        }
        release.SetResult();
        await running;

        // The newest network gets one check, however many bursts ended meanwhile; they did not queue a check each.
        await reasons.Count.Should().BeEqualTo(2);
        await reasons[0].Should().BeEqualTo("first");
        await reasons[1].Should().BeEqualTo("burst 3");
    }

    [Test]
    public async Task ATimerGapMeansTheComputerSlept()
    {
        var reasons = new List<string>();
        using var watch = new V2pnNetworkWatch(r => { lock (reasons) { reasons.Add(r); } return Task.CompletedTask; },
            TimeSpan.FromMilliseconds(20));
        var start = DateTime.UtcNow;

        watch.CheckForWake(start);
        watch.CheckForWake(start.AddSeconds(5));
        await Task.Delay(150);
        await reasons.Count.Should().BeEqualTo(0);

        watch.CheckForWake(start.AddMinutes(45));
        await WaitUntil(() => { lock (reasons) { return reasons.Count > 0; } });
        await reasons.Count.Should().BeEqualTo(1);
        await reasons[0].Should().StartWith("woke");
    }

    [Test]
    public async Task DisposeCancelsTheQuietPeriodAndIgnoresFurtherEvents()
    {
        var quiet = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var delayCalls = 0;
        var checks = 0;
        CancellationToken quietToken = default;
        using var watch = new V2pnNetworkWatch(_ =>
        {
            Interlocked.Increment(ref checks);
            return Task.CompletedTask;
        }, delay: (_, token) =>
        {
            delayCalls++;
            quietToken = token;
            return quiet.Task;
        });

        var pending = watch.SignalAsync("network changed");
        watch.Dispose();
        watch.Signal("late network notification");
        watch.CheckForWake(DateTime.UtcNow.AddMinutes(5));
        quiet.SetResult();
        await pending;

        await quietToken.IsCancellationRequested.Should().BeTrue();
        await delayCalls.Should().BeEqualTo(1);
        await checks.Should().BeEqualTo(0);
    }

    [Test]
    public async Task DisposeSkipsAQuietBurstWaitingForTheRunningCheck()
    {
        var finishCheck = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reasons = new List<string>();
        using var watch = new V2pnNetworkWatch(reason =>
        {
            reasons.Add(reason);
            return finishCheck.Task;
        }, delay: (_, _) => Task.CompletedTask);

        var running = watch.SignalAsync("running");
        var waiting = watch.SignalAsync("waiting");
        watch.Dispose();
        finishCheck.SetResult();
        await Task.WhenAll(running, waiting);

        await reasons.Count.Should().BeEqualTo(1);
        await reasons[0].Should().BeEqualTo("running");
    }

    [Test]
    public async Task DisposeDuringReplacementDoesNotFaultTheNewQuietPeriod()
    {
        var finishDelay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Action onCancellation = () => { };
        var checks = 0;
        using var watch = new V2pnNetworkWatch(_ =>
        {
            Interlocked.Increment(ref checks);
            return Task.CompletedTask;
        }, delay: async (_, token) =>
        {
            using var registration = token.Register(() => onCancellation());
            await finishDelay.Task;
        });
        onCancellation = watch.Dispose;

        // Cancelling the first delay disposes the replacement before its delay starts.
        var first = watch.SignalAsync("first");
        var replacement = watch.SignalAsync("replacement");
        finishDelay.SetResult();
        await Task.WhenAll(first, replacement);

        await checks.Should().BeEqualTo(0);
    }
}
