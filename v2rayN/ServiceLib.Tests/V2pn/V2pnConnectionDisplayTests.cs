namespace ServiceLib.Tests.V2pn;

public class V2pnConnectionDisplayTests
{
    private static readonly DateTime When = new(2026, 12, 27, 21, 33, 22, DateTimeKind.Local);
    private static readonly AvailabilityCheckResult Ok = new(AvailabilityState.Available, 82);
    private static readonly V2pnConnectionSnapshot Proxy = new(true, false, ESysProxyType.ForcedChange,
        EV2pnCoreState.Running, EV2pnFailure.None, false, AvailabilityState.Available);

    [Test]
    public async Task DisplayShowsActualModeAndCurrentProbe()
    {
        foreach (var (snapshot, expected) in new[]
        {
            (Proxy, EV2pnDisplayMode.SystemProxy),
            (Proxy with { SystemProxy = ESysProxyType.Pac }, EV2pnDisplayMode.Pac),
            (Proxy with { SystemProxy = ESysProxyType.Unchanged }, EV2pnDisplayMode.LocalPort),
            (Proxy with { EnableTun = true, SystemProxy = ESysProxyType.ForcedClear }, EV2pnDisplayMode.Vpn),
        })
        {
            var display = V2pnConnectionDisplay.Create(snapshot, Ok, When);
            await display.Mode.Should().BeEqualTo(expected);
            await display.Check.Time.Should().BeEqualTo(82);
            await display.CheckedAt.GetValueOrDefault().Should().BeEqualTo(When);
            await display.Busy.Should().BeFalse();
        }
    }

    [Test]
    public async Task NoPreviousLatencyOrTimestampAfterDisconnectOrDuringRestart()
    {
        foreach (var snapshot in new[]
        {
            Proxy with { HasServer = false },
            Proxy with { SystemProxy = ESysProxyType.ForcedClear },
            Proxy with { Core = EV2pnCoreState.Starting },
            Proxy with { Core = EV2pnCoreState.Stopped },
            Proxy with { Core = EV2pnCoreState.Restarting },
            Proxy with { Core = EV2pnCoreState.Failed, Failure = EV2pnFailure.KeepsStopping },
        })
        {
            var display = V2pnConnectionDisplay.Create(snapshot, Ok, When);
            await display.Check.IsAvailable.Should().BeFalse();
            await display.CheckedAt.HasValue.Should().BeFalse();
            await (display.Kind == EV2pnVerdictKind.Safe).Should().BeFalse();
        }
        var reconnecting = V2pnConnectionDisplay.Create(Proxy with { Core = EV2pnCoreState.Restarting }, Ok, When);
        await reconnecting.Busy.Should().BeTrue();
    }

    [Test]
    public async Task OnlyCompletedChecksHaveATimeAndFailuresKeepTheirCause()
    {
        foreach (var state in Enum.GetValues<AvailabilityState>())
        {
            var check = new AvailabilityCheckResult(state);
            var display = V2pnConnectionDisplay.Create(Proxy with { Check = state }, check, When);
            await display.CheckedAt.HasValue.Should().BeEqualTo(check.IsFailure || check.IsAvailable);
            await display.Check.State.Should().BeEqualTo(state);
        }
        var stale = V2pnConnectionDisplay.Create(Proxy, new(AvailabilityState.TimedOut), When);
        await stale.Verdict.Should().BeEqualTo(EV2pnVerdict.CheckProblem);
        await stale.CheckedAt.HasValue.Should().BeFalse();
    }

    [Test]
    public async Task NativeTooltipFitsWithoutBrokenFlagsOrNewLines()
    {
        await V2pnConnectionDisplay.SingleLine("  VPN\r\nСервер\t1  ", 20).Should().BeEqualTo("VPN Сервер 1");
        await V2pnConnectionDisplay.SingleLine("A🇯🇵 123", 4).Should().BeEqualTo("A…");
        await V2pnConnectionDisplay.SingleLine("a\u0301bcd", 2).Should().BeEqualTo("…");
        await V2pnConnectionDisplay.SingleLine(new string('x', 500), 127).Length.Should().BeEqualTo(127);
    }
}
