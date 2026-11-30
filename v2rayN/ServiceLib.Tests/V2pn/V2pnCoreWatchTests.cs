namespace ServiceLib.Tests.V2pn;

/// <summary>A core that dies is restarted with growing pauses, and not forever.</summary>
public class V2pnCoreWatchTests
{
    /// <summary>Tests that touch V2pnCoreWatch's static state take turns.</summary>
    public const string SharedState = "V2pnCoreWatch state";

    private static readonly DateTime _t0 = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task Pauses_Grow_ThenItGivesUp()
    {
        var policy = new V2pnRestartPolicy();
        var pauses = new List<double?>();
        for (var i = 0; i <= policy.MaxAttempts; i++)
        {
            pauses.Add(policy.NextDelay(_t0.AddSeconds(i))?.TotalSeconds);
        }

        await pauses.Take(policy.MaxAttempts).All(p => p > 0).Should().BeTrue();
        await pauses.Take(policy.MaxAttempts).SequenceEqual(pauses.Take(policy.MaxAttempts).OrderBy(p => p)).Should().BeTrue();
        await pauses.Last().HasValue.Should().BeFalse();
    }

    [Test]
    public async Task AMinuteOfUptime_StartsTheCountAgain()
    {
        var policy = new V2pnRestartPolicy();
        for (var i = 0; i < policy.MaxAttempts; i++)
        {
            policy.NextDelay(_t0);
        }
        policy.Started(_t0);

        var afterLongRun = policy.NextDelay(_t0.AddSeconds(61));

        await afterLongRun.HasValue.Should().BeTrue();
        await afterLongRun!.Value.TotalSeconds.Should().BeEqualTo(1);
    }

    [Test]
    public async Task AShortRun_DoesNotStartTheCountAgain()
    {
        var policy = new V2pnRestartPolicy();
        for (var i = 0; i < policy.MaxAttempts; i++)
        {
            policy.NextDelay(_t0);
            policy.Started(_t0);
        }

        await policy.NextDelay(_t0.AddSeconds(5)).HasValue.Should().BeFalse();
    }

    [Test]
    public async Task AUserConnect_StartsTheCountAgain()
    {
        var policy = new V2pnRestartPolicy();
        for (var i = 0; i < policy.MaxAttempts; i++)
        {
            policy.NextDelay(_t0);
        }
        policy.Reset();

        await policy.NextDelay(_t0).HasValue.Should().BeTrue();
    }

    private static Config ProxyConfig() => new()
    {
        TunModeItem = new() { EnableTun = false },
        SystemProxyItem = new() { SysProxyType = ESysProxyType.ForcedChange },
        V2pnKillSwitchItem = new() { Enabled = true },
    };

    [Test]
    [NotInParallel(SharedState)]
    public async Task ATakenPort_StaysTheCause_WhenTheFailureCarriesItsOwnWords()
    {
        V2pnCoreWatch.MarkStarting();
        V2pnCoreWatch.NoteProblem("Local port 10808 is used by another program", EV2pnFailureCause.PortBusy);
        // A later message without a cause does not make the port free again.
        V2pnCoreWatch.NoteProblem("Failed to run the core");

        // Read before the failure is marked, as StopAfterFailureAsync does: the screen reacts to the failed state.
        await V2pnCoreWatch.ObservedCause.Should().BeEqualTo(EV2pnFailureCause.PortBusy);
        await V2pnKillSwitch.CanHold(ProxyConfig(), V2pnCoreWatch.ObservedCause).Should().BeFalse();

        V2pnCoreWatch.MarkFailed(EV2pnFailure.StartFailed, "the validator's own words");

        await V2pnCoreWatch.FailureCause.Should().BeEqualTo(EV2pnFailureCause.PortBusy);
        await V2pnCoreWatch.FailureDetail.Should().BeEqualTo("the validator's own words");
        await V2pnKillSwitch.CanHold(ProxyConfig(), V2pnCoreWatch.FailureCause).Should().BeFalse();

        V2pnCoreWatch.MarkStarting();
        await V2pnCoreWatch.ObservedCause.Should().BeEqualTo(EV2pnFailureCause.Unknown);
        await V2pnKillSwitch.CanHold(ProxyConfig(), V2pnCoreWatch.ObservedCause).Should().BeTrue();
        V2pnCoreWatch.MarkStopped();
    }

    [Test]
    [NotInParallel(SharedState)]
    public async Task TwoExitsAtOnce_TakeOneRestart()
    {
        for (var round = 0; round < 50; round++)
        {
            V2pnCoreWatch.MarkStarting();
            V2pnCoreWatch.MarkRunning();
            using var start = new Barrier(4);
            var began = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Task.Run(() =>
            {
                start.SignalAndWait();
                return V2pnCoreWatch.TryBeginRestart(out _);
            })));

            await began.Count(b => b).Should().BeEqualTo(1);
            await V2pnCoreWatch.State.Should().BeEqualTo(EV2pnCoreState.Restarting);
        }
        V2pnCoreWatch.MarkStopped();
    }

    [Test]
    [NotInParallel(SharedState)]
    public async Task AnExit_WhenTheCoreIsNotRunning_IsNoRestart()
    {
        V2pnCoreWatch.MarkStarting();
        var whileStarting = V2pnCoreWatch.TryBeginRestart(out _);
        V2pnCoreWatch.MarkFailed(EV2pnFailure.StartFailed);
        var afterFailure = V2pnCoreWatch.TryBeginRestart(out _);
        var state = V2pnCoreWatch.State;
        V2pnCoreWatch.MarkStopped();
        var whileStopped = V2pnCoreWatch.TryBeginRestart(out _);

        await whileStarting.Should().BeFalse();
        await afterFailure.Should().BeFalse();
        await state.Should().BeEqualTo(EV2pnCoreState.Failed);
        await whileStopped.Should().BeFalse();
    }
}
