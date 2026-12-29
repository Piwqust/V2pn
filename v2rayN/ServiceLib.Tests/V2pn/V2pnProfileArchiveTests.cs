using System.IO.Compression;

namespace ServiceLib.Tests.V2pn;

public class V2pnProfileArchiveTests
{
    private static Config ConfigFor(int port) => new()
    {
        UiItem = new() { V2pnTrustedLan = "lan-" + port },
        Inbound = [new() { LocalPort = port, AllowLANConn = true }],
        WebDavItem = new() { Password = "private-" + port }
    };

    [Test]
    public async Task DatabaseBackupIncludesCommittedWalAndPreservesCurrentLan()
    {
        var root = Directory.CreateTempSubdirectory("v2pn-db-snapshot-");
        try
        {
            var source = root.CreateSubdirectory("source").FullName;
            var folder = root.CreateSubdirectory("guiConfigs").FullName;
            var stage = root.CreateSubdirectory("stage").FullName;
            var target = root.CreateSubdirectory("target").FullName;
            var dbPath = Path.Combine(source, V2pnProfileArchive.Database);
            var zip = Path.Combine(root.FullName, "profile.zip");
            var snapshot = Path.Combine(folder, V2pnProfileArchive.Database);
            File.WriteAllText(Path.Combine(source, Global.ConfigFileName), JsonUtils.Serialize(ConfigFor(10001),true,true));
            File.WriteAllText(Path.Combine(source, "custom.json"), "custom");
            File.WriteAllText(Path.Combine(source, "v2pn-week.json"), "private");
            File.WriteAllText(Path.Combine(source, "v2pn-delays.json"), "private");
            using (var db = new SQLiteConnection(dbPath, false))
            {
                db.ExecuteScalar<string>("PRAGMA journal_mode=WAL");
                db.CreateTable<ProfileItem>();
                db.CreateTable<SubItem>();
                db.Insert(new ProfileItem { IndexId = "test", Remarks = "example" });
                V2pnProfileArchive.CopyFiles(source, folder);
                db.Backup(snapshot, "main");
            }
            await File.ReadAllText(Path.Combine(folder, Global.ConfigFileName)).Contains("private-10001").Should().BeFalse();
            V2pnProfileArchive.Publish(folder, zip);
            V2pnProfileArchive.Stage(zip, stage, ConfigFor(10808));
            File.WriteAllText(Path.Combine(target, "custom.json"), "old");
            V2pnProfileArchive.Commit(stage, target);
            await File.ReadAllText(Path.Combine(target, "custom.json")).Should().BeEqualTo("custom");
            await File.Exists(Path.Combine(target, "v2pn-week.json")).Should().BeFalse();
            await File.Exists(Path.Combine(target, "v2pn-delays.json")).Should().BeFalse();
            var restored = JsonUtils.Deserialize<Config>(File.ReadAllText(Path.Combine(target, Global.ConfigFileName)))!;
            await restored.Inbound.Single().LocalPort.Should().BeEqualTo(10808);
            await restored.Inbound.Single().AllowLANConn.Should().BeTrue();
            await restored.UiItem.V2pnTrustedLan.Should().BeEqualTo("lan-10808");
            await restored.WebDavItem.Password.Should().BeEqualTo("private-10808");
            using var read = new SQLiteConnection(Path.Combine(target, V2pnProfileArchive.Database), false);
            await read.Table<ProfileItem>().Count().Should().BeEqualTo(1);
        }
        finally { root.Delete(true); }
    }

    [Test]
    public async Task FailedReplacementRestoresAllAlreadyChangedFiles()
    {
        var root = Directory.CreateTempSubdirectory("v2pn-db-undo-");
        try
        {
            var stage = root.CreateSubdirectory("stage").FullName;
            var target = root.CreateSubdirectory("existing").FullName;
            File.WriteAllText(Path.Combine(stage, "a.txt"), "added");
            File.WriteAllText(Path.Combine(stage, "b.txt"), "replacement");
            File.WriteAllText(Path.Combine(target, "b.txt"), "original");
            Directory.CreateDirectory(Path.Combine(target, "z.txt"));
            File.WriteAllText(Path.Combine(stage, "z.txt"), "cannot write here");
            var refused = false;
            try { V2pnProfileArchive.Commit(stage, target); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { refused = true; }
            await refused.Should().BeTrue();
            await File.ReadAllText(Path.Combine(target, "b.txt")).Should().BeEqualTo("original");
            await File.Exists(Path.Combine(target, "a.txt")).Should().BeFalse();
        }
        finally { root.Delete(true); }
    }

    [Test]
    public async Task PartialOrDuplicateProfilesAreRejectedBeforeExit()
    {
        foreach (var paths in new[] { new[] { "other/guiConfigs.txt" },
            new[] { "guiConfigs/guiNConfig.json", "guiConfigs/guiNConfig.json" },
            new[] { "guiConfigs/guiNConfig.json", "guiConfigs/guiNDB.db-wal" },
            new[] { "guiConfigs/guiNConfig.json", "guiConfigs/guiNDB.db" } })
        {
            var root = Directory.CreateTempSubdirectory("v2pn-db-invalid-");
            try
            {
                var stage = root.CreateSubdirectory("stage").FullName;
                var file = Path.Combine(root.FullName, "incomplete.zip");
                using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
                    foreach (var name in paths)
                    {
                        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                        writer.Write(JsonUtils.Serialize(ConfigFor(10001),true,true));
                    }
                var refused = false;
                try { V2pnProfileArchive.Stage(file, stage, ConfigFor(10808)); }
                catch (Exception ex) when (ex is InvalidDataException or SQLiteException) { refused = true; }
                await refused.Should().BeTrue();
            }
            finally { root.Delete(true); }
        }
    }
}
