namespace ServiceLib.Tests.V2pn;

public class V2pnStartupRecoveryTests
{
    private static Config Example() => new()
    {
        UiItem = new() { V2pnControl = EV2pnControlLevel.Control, V2pnTrustedLan = "test", V2pnDevMode = true },
        Inbound = [new() { LocalPort = 24567, AllowLANConn = true }]
    };

    [Test]
    public async Task BrokenSettingsNeverBecomeANewDefaultProfile()
    {
        foreach (var json in new[] { "", "{", "null", "{}", "{\"Inbound\":[]}", "{\"Inbound\":[null]}" })
            await ConfigTextHandler.CanInitialize(JsonUtils.Deserialize<Config>(json)).Should().BeFalse();
        await ConfigTextHandler.CanInitialize(Example()).Should().BeTrue();
        await ConfigTextHandler.CanInitialize(new() { UiItem = new() }).Should().BeTrue();
    }

    [Test]
    public async Task ExplicitRecoveryPreservesLanButNotOldControlGrants()
    {
        var dir = Directory.CreateTempSubdirectory("v2pn-damaged-");
        V2pnBackups.TestFolder.Value = dir.FullName;
        try
        {
            var path = Path.Combine(dir.FullName, Global.ConfigFileName);
            File.WriteAllText(path, "{broken");
            var unavailable = false;
            await V2pnBackups.RecoverDamagedSettings(p => { unavailable = p == null; return false; }).Should().BeFalse();
            await unavailable.Should().BeTrue();
            await Directory.Exists(V2pnBackups.Folder).Should().BeFalse();
            await File.ReadAllText(path).Should().BeEqualTo("{broken");
            // No copy, and the person agrees to default settings: the damaged file is kept aside, never overwritten.
            await V2pnBackups.RecoverDamagedSettings(p => p == null).Should().BeTrue();
            await V2pnBackups.StartedWithDefaults.Should().BeTrue();
            await File.Exists(path).Should().BeFalse();
            var aside = Directory.GetFiles(V2pnBackups.Folder, "damaged-*.bin").Single();
            await File.ReadAllText(aside).Should().BeEqualTo("{broken");
            File.Delete(aside);
            File.WriteAllText(path, JsonUtils.Serialize(Example(), true, true));
            await V2pnBackups.Capture().Should().BeTrue();
            V2pnBackups.Schedule(V2pnBackups.List().Single());
            File.WriteAllText(path, "{broken");
            await V2pnBackups.RecoverDamagedSettings(_ => false).Should().BeFalse();
            await File.ReadAllText(path).Should().BeEqualTo("{broken");
            await V2pnBackups.Waiting.Should().BeTrue();
            await V2pnBackups.RecoverDamagedSettings(p => p is { LanEnabled: true, TrustedOnly: true }).Should().BeTrue();
            var restored = JsonUtils.Deserialize<Config>(File.ReadAllText(path))!;
            await restored.Inbound.Single().LocalPort.Should().BeEqualTo(24567);
            await restored.Inbound.Single().AllowLANConn.Should().BeTrue();
            await restored.UiItem.V2pnTrustedLan.Should().BeEqualTo("test");
            await restored.UiItem.V2pnDevMode.Should().BeFalse();
            await restored.UiItem.V2pnControl.Should().BeEqualTo(EV2pnControlLevel.Off);
            await V2pnBackups.Waiting.Should().BeFalse();
            var copy = Directory.GetFiles(V2pnBackups.Folder, "damaged-*.bin").Single();
            await File.ReadAllText(copy).Should().BeEqualTo("{broken");
            await V2pnBackups.RecoverDamagedSettings(_ => true).Should().BeFalse();
        }
        finally { V2pnBackups.TestFolder.Value = null; dir.Delete(true); }
    }

    [Test]
    public async Task RecoveryHonorsConcurrentEditsAndSkipsTamperedBackups()
    {
        var dir = Directory.CreateTempSubdirectory("v2pn-damaged-");
        V2pnBackups.TestFolder.Value = dir.FullName;
        try
        {
            var path = Path.Combine(dir.FullName, Global.ConfigFileName);
            File.WriteAllText(path, JsonUtils.Serialize(Example(), true, true));
            await V2pnBackups.Capture().Should().BeTrue();
            File.WriteAllText(path, "{");
            var result = V2pnBackups.RecoverDamagedSettings(_ => { File.WriteAllText(path, "other"); return true; });
            await result.Should().BeFalse();
            File.WriteAllText(Path.Combine(V2pnBackups.Folder, V2pnBackups.List().Single()), "{}");
            var noCopy = false;
            await V2pnBackups.RecoverDamagedSettings(point => { noCopy = point == null; return false; }).Should().BeFalse();
            await noCopy.Should().BeTrue();
            await File.ReadAllText(path).Should().BeEqualTo("other");
        }
        finally { V2pnBackups.TestFolder.Value = null; dir.Delete(true); }
    }
}
