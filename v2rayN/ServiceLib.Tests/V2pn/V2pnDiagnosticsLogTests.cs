namespace ServiceLib.Tests.V2pn;

/// <summary>What the log says about the start and about the network: the missing pieces of two real episodes.</summary>
public class V2pnDiagnosticsLogTests
{
    [Test]
    public async Task TheStart_IsOneLineOfStepsWithTheTimeSinceTheProcessBegan()
    {
        IReadOnlyList<(string Name, TimeSpan At)> phases =
        [
            ("runtime up", TimeSpan.FromSeconds(1.04)),
            ("window system up", TimeSpan.FromSeconds(44.5)),
            ("connection verified", TimeSpan.FromSeconds(52)),
        ];

        var text = V2pnRunTrail.FormatPhases(phases, TimeSpan.FromSeconds(25));

        await text.Should().Contain("runtime up 1.0 s, window system up 44.5 s, connection verified 52.0 s");
        await text.Should().Contain("the process began 25 s after Windows did");
    }

    [Test]
    public async Task AProcessStartedLongAfterWindows_SaysNothingAboutTheBoot()
    {
        IReadOnlyList<(string Name, TimeSpan At)> phases = [("runtime up", TimeSpan.FromSeconds(1))];

        await V2pnRunTrail.FormatPhases(phases, TimeSpan.FromHours(30)).Should().NotContain("Windows");
        await V2pnRunTrail.FormatPhases(phases, null).Should().NotContain("Windows");
    }

    [Test]
    public async Task TheFirstSnapshot_ListsTheAdapters()
    {
        var text = V2pnNetworkSnapshot.Diff(null, ["Wi-Fi (Wireless80211, gateway)", "sing-tun (Unknown, no gateway)"]);

        await text.Should().BeEqualTo("adapters up: Wi-Fi (Wireless80211, gateway); sing-tun (Unknown, no gateway)");
    }

    [Test]
    public async Task ALaterSnapshot_SaysWhatCameAndWhatWent()
    {
        var before = new[] { "Ethernet (Ethernet, gateway)", "sing-tun (Unknown, no gateway)" };
        var after = new[] { "Wi-Fi (Wireless80211, gateway)", "sing-tun (Unknown, no gateway)" };

        var text = V2pnNetworkSnapshot.Diff(before, after);

        await text.Should().Contain("now up: Wi-Fi (Wireless80211, gateway)");
        await text.Should().Contain("no longer up: Ethernet (Ethernet, gateway)");
        await text.Should().NotContain("sing-tun");
    }

    [Test]
    public async Task NothingNew_IsSaidSo()
    {
        var same = new[] { "Wi-Fi (Wireless80211, gateway)" };

        await V2pnNetworkSnapshot.Diff(same, same).Should().Contain("the same as before");
        await V2pnNetworkSnapshot.Diff(null, []).Should().BeEqualTo("adapters up: none");
    }

    [Test]
    public async Task TheLogCarriesNoAddresses()
    {
        // Names and kinds only: the log is shared when something is reported.
        foreach (var line in V2pnNetworkSnapshot.Take())
        {
            await Regex.IsMatch(line, @"\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}").Should().BeFalse();
        }
    }
}
