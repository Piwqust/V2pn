namespace ServiceLib.Tests.V2pn;

/// <summary>Which server "Fastest" means, what a quick recheck tests, and "Recent".</summary>
public class V2pnServerPickerTests
{
    private sealed record S(string Id, int Delay, bool Flaky = false);

    private static ProfileItem Server(string id, string subid, string remarks) => new() { IndexId = id, Subid = subid, Remarks = remarks };

    // The country is the first word of the name; "?" is a server whose country nothing tells.
    private static V2pnReplacements Around(ProfileItem current, IEnumerable<ProfileItem> all, params string[] hidden) =>
        V2pnServerPicker.Replacements(current, all,
            p => p.Remarks.StartsWith('?') ? null : p.Remarks.Split(' ')[0],
            p => hidden.Contains(p.IndexId));

    private static string Ids(IEnumerable<ProfileItem> servers) => string.Join(",", servers.Select(s => s.IndexId));

    [Test]
    public async Task AReplacement_ComesFromTheSameSubscription_AndOthersAreKeptApart()
    {
        var current = Server("now", "paid", "DE Frankfurt");
        var all = new[]
        {
            current,
            Server("own-de", "paid", "DE Berlin"),
            Server("own-nl", "paid", "NL Amsterdam"),
            Server("free-de", "free", "DE Free"),
            Server("hand-de", "", "DE By hand"),
            Server("free-fr", "free", "FR Free"),
        };

        var found = Around(current, all);

        await Ids(found.SameCountry).Should().BeEqualTo("own-de");
        await Ids(found.SameCountryElsewhere).Should().BeEqualTo("free-de,hand-de");
        await Ids(found.OtherCountries).Should().BeEqualTo("own-nl");
    }

    [Test]
    public async Task AReplacement_IsNeverAServerThePartnerHides()
    {
        var current = Server("now", "partner", "DE Frankfurt");
        var all = new[]
        {
            current,
            Server("closed-de", "partner", "DE Reserved"),
            Server("closed-nl", "partner", "NL Reserved"),
            Server("closed-elsewhere", "other", "DE Closed"),
            Server("open-de", "partner", "DE Berlin"),
        };

        var found = Around(current, all, "closed-de", "closed-nl", "closed-elsewhere");

        await Ids(found.SameCountry).Should().BeEqualTo("open-de");
        await Ids(found.SameCountryElsewhere).Should().BeEqualTo("");
        await Ids(found.OtherCountries).Should().BeEqualTo("");
    }

    [Test]
    public async Task AServerAddedByHand_IsReplacedByOnesAddedByHand()
    {
        var current = Server("now", "", "DE Mine");
        var all = new[] { current, Server("mine-2", null!, "DE Mine too"), Server("sub-de", "free", "DE Free"), Server("mine-nl", "", "NL Mine") };

        var found = Around(current, all);

        await Ids(found.SameCountry).Should().BeEqualTo("mine-2");
        await Ids(found.SameCountryElsewhere).Should().BeEqualTo("sub-de");
        // Without a subscription there is no "other countries of this subscription" to offer.
        await Ids(found.OtherCountries).Should().BeEqualTo("");
    }

    [Test]
    public async Task WithoutACountry_NothingCountsAsTheSameCountry()
    {
        var current = Server("now", "paid", "? Unknown");
        var found = Around(current, [current, Server("also-unknown", "paid", "? Unknown too"), Server("de", "paid", "DE Berlin")]);

        await Ids(found.SameCountry).Should().BeEqualTo("");
        await Ids(found.SameCountryElsewhere).Should().BeEqualTo("");
        await Ids(found.OtherCountries).Should().BeEqualTo("also-unknown,de");
    }

    private static S? Fastest(params S[] servers) => V2pnServerPicker.PickFastest(servers, s => s.Delay, s => s.Flaky);

    [Test]
    public async Task Fastest_IsTheQuickestThatAnswered()
    {
        await Fastest(new("a", 90), new("b", 40), new("c", -1), new("d", 0))!.Id.Should().BeEqualTo("b");
        await (Fastest(new("a", -1), new("b", 0)) == null).Should().BeTrue();
    }

    [Test]
    public async Task Fastest_PassesOverAFlakyServer_UnlessAllAreFlaky()
    {
        await Fastest(new("quick-but-flaky", 20, Flaky: true), new("steady", 60))!.Id.Should().BeEqualTo("steady");
        await Fastest(new("a", 20, Flaky: true), new("b", 60, Flaky: true))!.Id.Should().BeEqualTo("a");
    }

    [Test]
    public async Task Fastest_TakesOnlyResultsNearTheNewest()
    {
        var now = new DateTime(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);
        var at = new Dictionary<string, DateTime?>
        {
            ["old-quick"] = now.AddHours(-3),
            ["fresh"] = now,
            ["fresh-earlier"] = now.AddMinutes(-20),
            ["no-time"] = null,
        };
        var servers = new S[] { new("old-quick", 15), new("fresh", 80), new("fresh-earlier", 70), new("no-time", 10) };

        var picked = V2pnServerPicker.PickFastest(servers, s => s.Delay, s => s.Flaky, s => at[s.Id]);
        await picked!.Id.Should().BeEqualTo("fresh-earlier");

        // Results kept by an older V2pn have no time: then all of them compete, as before.
        var legacy = V2pnServerPicker.PickFastest(servers, s => s.Delay, s => s.Flaky, _ => null);
        await legacy!.Id.Should().BeEqualTo("no-time");
    }

    [Test]
    public async Task Candidates_AreTheQuickest_ThenFavorites_ThenRecent_EachOnce_AtMost24()
    {
        var all = Enumerable.Range(1, 40).Select(i => new S($"s{i}", i * 10)).ToList();
        var favorites = new[] { all[30], all[0] };
        var recent = new HashSet<string> { "s35", "s1" };

        var picked = V2pnServerPicker.Candidates(all, favorites, recent, s => s.Id, s => s.Delay, items => items);

        await picked.Take(12).Select(s => s.Id).SequenceEqual(Enumerable.Range(1, 12).Select(i => $"s{i}")).Should().BeTrue();
        await picked.Select(s => s.Id).Contains("s31").Should().BeTrue();
        await picked.Select(s => s.Id).Contains("s35").Should().BeTrue();
        await (picked.Count(s => s.Id == "s1") == 1).Should().BeTrue();

        var many = Enumerable.Range(1, 40).Select(i => new S($"f{i}", -1)).ToList();
        await V2pnServerPicker.Candidates(many, many, new HashSet<string>(), s => s.Id, s => s.Delay, items => items).Count.Should().BeEqualTo(24);
    }

    [Test]
    public async Task Remember_PutsTheServerFirst_KeepsEight()
    {
        var recent = Enumerable.Range(1, 8).Select(i => $"s{i}").ToList();

        await V2pnServerPicker.Remember(recent, "s5").Should().BeTrue();
        await string.Join(",", recent).Should().BeEqualTo("s5,s1,s2,s3,s4,s6,s7,s8");
        await V2pnServerPicker.Remember(recent, "s9").Should().BeTrue();
        await recent.Count.Should().BeEqualTo(8);
        await recent[0].Should().BeEqualTo("s9");
        await V2pnServerPicker.Remember(recent, "s9").Should().BeFalse();
        await V2pnServerPicker.Remember(recent, null).Should().BeFalse();
    }
}
