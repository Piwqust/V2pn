using System.Formats.Tar;
using System.IO.Compression;

namespace ServiceLib.Tests.V2pn;

public class V2pnCoreInstallerTests
{
    private sealed class Sandbox : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("v2pn-core-");
        public string Dir => _root.FullName;
        public string FileAt(string name) => Path.Combine(Dir, name);

        public string Zip(params (string Name, string Content)[] entries)
        {
            var path = FileAt("update.zip");
            using var file = File.Create(path);
            using var zip = new ZipArchive(file, ZipArchiveMode.Create);
            foreach (var (name, content) in entries)
            {
                using var stream = zip.CreateEntry(name).Open();
                stream.Write(Encoding.UTF8.GetBytes(content));
            }
            return path;
        }

        public void Dispose() => _root.Delete(true);
    }

    [Test]
    public async Task ZipChangesOnlyTheCoreAndItsBundledDriver()
    {
        using var box = new Sandbox();
        File.WriteAllText(box.FileAt("xray.exe"), "old");
        File.WriteAllText(box.FileAt("geoip.dat"), "user-geo");
        File.WriteAllText(box.FileAt("config.json"), "user-config");
        var archive = box.Zip(("release/xray.exe", "new"), ("release/wintun.dll", "driver"),
            ("geoip.dat", "other"), ("config.json", "other"), ("release/extra.txt", "extra"));

        V2pnCoreInstaller.Install(ECoreType.Xray, archive, box.Dir, ["xray.exe"]);

        await File.ReadAllText(box.FileAt("xray.exe")).Should().BeEqualTo("new");
        await File.ReadAllText(box.FileAt("wintun.dll")).Should().BeEqualTo("driver");
        await File.ReadAllText(box.FileAt("geoip.dat")).Should().BeEqualTo("user-geo");
        await File.ReadAllText(box.FileAt("config.json")).Should().BeEqualTo("user-config");
        await File.Exists(box.FileAt("extra.txt")).Should().BeFalse();
        await Directory.GetFiles(box.Dir, ".v2pn-*").Length.Should().BeEqualTo(0);
    }

    [Test]
    public async Task SingBoxUpdatesItsCronetLibraryWithoutReplacingOtherDlls()
    {
        using var box = new Sandbox();
        File.WriteAllText(box.FileAt("libcronet.dll"), "old");
        File.WriteAllText(box.FileAt("unrelated.dll"), "keep");
        var archive = box.Zip(("release/sing-box.exe", "new"), ("release/libcronet.dll", "library"),
            ("release/unrelated.dll", "other"));

        V2pnCoreInstaller.Install(ECoreType.sing_box, archive, box.Dir, ["sing-box-client.exe", "sing-box.exe"]);

        await File.ReadAllText(box.FileAt("sing-box.exe")).Should().BeEqualTo("new");
        await File.ReadAllText(box.FileAt("libcronet.dll")).Should().BeEqualTo("library");
        await File.ReadAllText(box.FileAt("unrelated.dll")).Should().BeEqualTo("keep");
    }

    [Test]
    public async Task TarballKeepsExistingSubdirectoriesAndUpdatesThePreferredExecutable()
    {
        using var box = new Sandbox();
        var kept = Directory.CreateDirectory(box.FileAt("personal"));
        var note = Path.Combine(kept.FullName, "note.txt");
        File.WriteAllText(note, "keep");
        File.WriteAllText(box.FileAt("sing-box-client"), "old");
        var path = box.FileAt("update.tar.gz");
        using (var file = File.Create(path))
        using (var gzip = new GZipStream(file, CompressionLevel.Fastest))
        using (var tar = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: true))
        {
            using var data = new MemoryStream("new"u8.ToArray());
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "release/sing-box") { DataStream = data });
        }

        V2pnCoreInstaller.Install(ECoreType.sing_box, path, box.Dir, ["sing-box-client", "sing-box"]);

        await File.ReadAllText(box.FileAt("sing-box-client")).Should().BeEqualTo("new");
        await File.ReadAllText(note).Should().BeEqualTo("keep");
        await File.Exists(box.FileAt("note.txt")).Should().BeFalse();
        await Directory.Exists(box.FileAt("release")).Should().BeFalse();
    }

    [Test]
    public async Task WindowsMihomoZipUpdatesTheExistingCanonicalName()
    {
        using var box = new Sandbox();
        File.WriteAllText(box.FileAt("mihomo.exe"), "old");
        var archive = box.Zip(("mihomo-windows-amd64-v1.exe", "new"));

        V2pnCoreInstaller.Install(ECoreType.mihomo, archive, box.Dir,
            ["mihomo-windows-amd64-v1.exe", "mihomo-windows-arm64.exe", "clash.exe", "mihomo.exe"]);

        await File.ReadAllText(box.FileAt("mihomo.exe")).Should().BeEqualTo("new");
        await File.Exists(box.FileAt("mihomo-windows-amd64-v1.exe")).Should().BeFalse();
    }

    [Test]
    public async Task GzipReplacesTheBinaryActuallyUsedByTheLauncher()
    {
        using var box = new Sandbox();
        File.WriteAllText(box.FileAt("mihomo-linux-amd64-v1"), "old");
        File.WriteAllText(box.FileAt("mihomo"), "other");
        var path = box.FileAt("update.gz");
        using (var file = File.Create(path))
        using (var gzip = new GZipStream(file, CompressionLevel.Fastest))
        {
            gzip.Write("new"u8);
        }

        V2pnCoreInstaller.Install(ECoreType.mihomo, path, box.Dir, ["mihomo-linux-amd64-v1", "mihomo"]);

        await File.ReadAllText(box.FileAt("mihomo-linux-amd64-v1")).Should().BeEqualTo("new");
        await File.ReadAllText(box.FileAt("mihomo")).Should().BeEqualTo("other");
    }

    [Test]
    public async Task MissingEmptyDuplicateAndUnsafeEntriesNeverReplaceTheOldCore()
    {
        using var box = new Sandbox();
        File.WriteAllText(box.FileAt("xray.exe"), "old");
        foreach (var entry in new[] { "other.exe", "xray.exe", "../xray.exe", "duplicate" })
        {
            var archive = entry == "duplicate"
                ? box.Zip(("a/xray.exe", "new"), ("b/xray.exe", "other"))
                : box.Zip((entry, entry == "xray.exe" ? "" : "bad"));
            var rejected = false;
            try
            {
                V2pnCoreInstaller.Install(ECoreType.Xray, archive, box.Dir, ["xray.exe"]);
            }
            catch (InvalidDataException)
            {
                rejected = true;
            }
            await rejected.Should().BeTrue();
            await File.ReadAllText(box.FileAt("xray.exe")).Should().BeEqualTo("old");
            await Directory.GetFiles(box.Dir, ".v2pn-*").Length.Should().BeEqualTo(0);
        }
    }

    [Test]
    public async Task ABlockedDriverDestinationRollsBackTheAlreadyInstalledExecutable()
    {
        using var box = new Sandbox();
        File.WriteAllText(box.FileAt("xray.exe"), "old");
        Directory.CreateDirectory(box.FileAt("wintun.dll"));
        var archive = box.Zip(("xray.exe", "new"), ("wintun.dll", "driver"));
        var failed = false;
        try
        {
            V2pnCoreInstaller.Install(ECoreType.Xray, archive, box.Dir, ["xray.exe"]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failed = true;
        }
        await failed.Should().BeTrue();
        await File.ReadAllText(box.FileAt("xray.exe")).Should().BeEqualTo("old");
        await Directory.Exists(box.FileAt("wintun.dll")).Should().BeTrue();
        await Directory.GetFiles(box.Dir, ".v2pn-*").Length.Should().BeEqualTo(0);
    }
}
