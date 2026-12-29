using ServiceLib.Services;

namespace ServiceLib.Tests.V2pn;

public class V2pnCrashRecoveryTests
{
    [Test]
    public async Task AChildThatExitsBeforeAdoptionStillReportsItsCode()
    {
        // Only a private shell that immediately exits. No core, configuration or network access.
        var windows = OperatingSystem.IsWindows();
        using var child = new ProcessService(
            windows ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : "/bin/sh",
            windows ? "/d /c exit 37" : "-c \"exit 37\"",
            Path.GetTempPath(), false, false, null, null);
        var first = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        child.ExitedUnexpectedly += code => first.TrySetResult(code);
        await child.StartAsync();
        var code = await first.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await code.Should().BeEqualTo(37);

        // CoreManager can attach later, after the process has already raised Exited.
        var late = new List<int>();
        child.ExitedUnexpectedly += late.Add;
        await late.Single().Should().BeEqualTo(37);
        await child.HasExited.Should().BeTrue();
    }

    [Test]
    public async Task AnExitAndConcurrentAdoptionNotifyOnce()
    {
        for (var i = 0; i < 50; i++)
        {
            var signal = new V2pnExitSignal();
            var delivered = 0;
            await Task.WhenAll(Task.Run(() => { signal.Exited += _ => Interlocked.Increment(ref delivered); }),
                Task.Run(() => signal.Report(1)));
            signal.Report(2);
            await delivered.Should().BeEqualTo(1);
        }
    }

    [Test]
    public async Task IntentionalStopSuppressesPendingAndFutureExits()
    {
        var delivered = 0;
        var early = new V2pnExitSignal();
        early.Report(1);
        early.RequestStop();
        early.Exited += _ => delivered++;
        var running = new V2pnExitSignal();
        running.Exited += _ => delivered++;
        running.RequestStop();
        running.Report(1);
        await delivered.Should().BeEqualTo(0);
    }

    [Test]
    public async Task ADelayedRetryCannotSupersedeANewRequestOrQueueTwice()
    {
        var gate = new V2pnReloadGate();
        var original = gate.Requests;
        gate.Request();
        await gate.TryRequestRecovery(original).Should().BeFalse();
        var current = gate.Requests;
        var retries = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => Task.Run(() => gate.TryRequestRecovery(current))));
        await retries.Count(ok => ok).Should().BeEqualTo(1);
        await gate.Requests.Should().BeEqualTo(current + 1);
    }
}
