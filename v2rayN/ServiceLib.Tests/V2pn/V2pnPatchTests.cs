namespace ServiceLib.Tests.V2pn;

public class V2pnPatchTests
{
    [Test]
    public async Task CorruptDuplicateIsReplacedBeforeRestoring()
    {
        var root = Directory.CreateTempSubdirectory("v2pn-copy-test-");
        V2pnBackups.TestFolder.Value = root.FullName;
        try
        {
            var current = Path.Combine(root.FullName, Global.ConfigFileName);
            var prior = new Config { UiItem = new() { V2pnBlockAds = true }, TunModeItem = new() };
            File.WriteAllText(current, JsonUtils.Serialize(prior, true, true));
            await V2pnBackups.Capture().Should().BeTrue();
            V2pnBackups.Schedule(V2pnBackups.List().Single());
            var today = new Config { UiItem = new() { V2pnBlockAds = false, V2pnTrustedLan = "home" }, TunModeItem = new() };
            File.WriteAllText(current, JsonUtils.Serialize(today, true, true));
            await V2pnBackups.Capture().Should().BeTrue();
            var damaged = V2pnBackups.List().Single(n => n != V2pnBackups.ScheduledName());
            File.WriteAllText(Path.Combine(V2pnBackups.Folder, damaged), "invalid");
            await V2pnBackups.List().Length.Should().BeEqualTo(1);
            var requested = V2pnBackups.ScheduledName();
            var restored = V2pnBackups.RestoreAtStartup(today);
            await restored.UiItem.V2pnBlockAds.Should().BeTrue();
            await (restored.UiItem.V2pnTrustedLan == "home").Should().BeTrue();
            V2pnBackups.Schedule(V2pnBackups.List().Single(n => n != requested));
            await V2pnBackups.RestoreAtStartup(restored).UiItem.V2pnBlockAds.Should().BeFalse();
        }
        finally { V2pnBackups.TestFolder.Value = null; root.Delete(true); }
    }

    [Test]
    public async Task FailedRestoreCannotReappearAtAnotherLaunch()
    {
        var root = Directory.CreateTempSubdirectory("v2pn-request-test-");
        V2pnBackups.TestFolder.Value = root.FullName;
        try
        {
            var current = Path.Combine(root.FullName, Global.ConfigFileName);
            var c = new Config { UiItem = new(), TunModeItem = new() };
            var json = JsonUtils.Serialize(c, true, true);
            File.WriteAllText(current, json);
            await V2pnBackups.Capture().Should().BeTrue();
            var name = V2pnBackups.List().Single();
            V2pnBackups.Schedule(name);
            var path = Path.Combine(V2pnBackups.Folder, name);
            File.WriteAllText(path, "{}");
            await ReferenceEquals(c, V2pnBackups.RestoreAtStartup(c)).Should().BeTrue();
            await V2pnBackups.Waiting.Should().BeFalse();
            await File.ReadAllText(current).Should().BeEqualTo(json);
            await V2pnBackups.Capture(automatic: true).Should().BeTrue();
            await V2pnBackups.List().Length.Should().BeEqualTo(1);
            await ReferenceEquals(c, V2pnBackups.RestoreAtStartup(c)).Should().BeTrue();
        }
        finally { V2pnBackups.TestFolder.Value = null; root.Delete(true); }
    }

    [Test]
    public async Task ScheduledPointSurvivesRetentionAndPreviewHidesSensitiveFields()
    {
        var root = Directory.CreateTempSubdirectory("v2pn-retention-test-");
        V2pnBackups.TestFolder.Value = root.FullName;
        try
        {
            var current = Path.Combine(root.FullName, Global.ConfigFileName);
            var prior = new Config { UiItem = new() { V2pnBlockAds = true }, TunModeItem = new() };
            File.WriteAllText(current, JsonUtils.Serialize(prior, true, true));
            await V2pnBackups.Capture().Should().BeTrue();
            var name = V2pnBackups.List().Single();
            V2pnBackups.Schedule(name);
            var today = new Config { UiItem = new() { V2pnTrustedLan = "private-network" }, TunModeItem = new() };
            for (var i = 0; i < 23; i++)
            {
                today.IndexId = "secret-server-" + i;
                File.WriteAllText(current, JsonUtils.Serialize(today, true, true));
                await V2pnBackups.Capture().Should().BeTrue();
            }
            var list = V2pnBackups.List();
            await (list.Length <= 21 && list.Contains(name)).Should().BeTrue();
            var sections = V2pnBackups.Preview(name, today);
            await sections.Length.Should().BeEqualTo(1);
            await sections.Single().Equals("UiItem", StringComparison.OrdinalIgnoreCase).Should().BeTrue();
            var restored = V2pnBackups.RestoreAtStartup(today);
            await restored.UiItem.V2pnBlockAds.Should().BeTrue();
            await restored.IndexId.Should().BeEqualTo(today.IndexId);
        }
        finally { V2pnBackups.TestFolder.Value = null; root.Delete(true); }
    }

    [Test]
    public async Task WeekUsesLocalMidnightAndIncludesEmptyDays()
    {
        var today = new DateTime(2026, 12, 29);
        var at = new DateTimeOffset(today).ToUnixTimeSeconds();
        var days = V2pnDay.Week([new(at - 8 * 86400, "ok", 1), new(at - 1, "miss", 0),
            new(at, "ok", 70), new(at + 1, "traffic", 512), new(at + 1, "recovered", 7700)], today);
        await days.Length.Should().BeEqualTo(7);
        await days.Sum(d => d.Passed).Should().BeEqualTo(1);
        await days[^2].Missed.Should().BeEqualTo(1);
        await days[^1].Missed.Should().BeEqualTo(0);
        await days[^1].Traffic.Should().BeEqualTo(512L);
        await (days[^1].LastRecovery == 7700L).Should().BeTrue();
        await days[0].Items.Length.Should().BeEqualTo(0);
    }

    [Test]
    public async Task InvalidLocalHistoryNeverContributesToTotals()
    {
        const long now = 1999999;
        foreach (var e in new V2pnEvent[] { new(now, "traffic", long.MaxValue), new(now, "traffic", -4),
            new(now, "unexpected", 0), new(now, "ok", 1, "private"), new(now, "sample", 1, "private"),
            new(now+1, "ok", 0), new(0, "ok", 0), new(now, "speed", -4, V2pnHistory.Key("s","n")) })
            await V2pnHistory.Valid(e, now).Should().BeFalse();
        await V2pnHistory.Valid(new(now, "sample", -1, V2pnHistory.Key("s","n")), now).Should().BeTrue();
    }

    [Test]
    public async Task HistoryCanRoundTripWithReflectionDisabled()
    {
        V2pnEvent[] events = [new(10, "miss", 0), new(12, "sample", -1, V2pnHistory.Key("s1", "n"))];
        var type = V2pnHistoryJson.Default.V2pnEventArray;
        var json = System.Text.Json.JsonSerializer.Serialize(events, type);
        var read = System.Text.Json.JsonSerializer.Deserialize(json, type);
        await (read != null && events.SequenceEqual(read)).Should().BeTrue();
    }

    [Test]
    public async Task EvenMedianRoundsAndDoesNotOverflow()
    {
        await V2pnQuality.From([-1, 21, 40]).Median.Should().BeEqualTo(31);
        await V2pnQuality.From([int.MaxValue, int.MaxValue]).Median.Should().BeEqualTo(int.MaxValue);
    }
}
