extern alias AmazToolAssembly;

using UpdateProfile = AmazToolAssembly::AmazTool.UpdateProfile;

namespace ServiceLib.Tests.V2pn;

public class UpdateProfileTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"v2pn profile {Guid.NewGuid():N}");
    private string Stage => Path.Combine(_root, ".v2pn-update", "stage", "V2pn");
    private string Scratch => Path.Combine(_root, ".v2pn-update", "profile");
    private string Config => Path.Combine(_root, "binConfigs", "config.json");
    private string Geo => Path.Combine(_root, "bin", "geosite.dat");
    private string PackageGeo => Path.Combine(Stage, "bin", "geosite.dat");
    private string Hash => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Config))).ToLowerInvariant();

    private static void Put(string path, string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, value);
    }

    [Before(Test)]
    public void Arrange()
    {
        Put(Config, """{"routing":{"rules":[{"domain":["geosite:ru-blocked"],"ip":["geoip:private"]}]}}""");
        Put(Path.Combine(_root, "bin", "xray", "xray.exe"), "installed");
        Put(Path.Combine(Stage, "bin", "xray", "xray.exe"), "bundled");
        Put(Geo, "ru-blocked");
        Put(PackageGeo, "default");
        Put(Path.Combine(Stage, "bin", "geoip.dat"), "private");
        Put(Path.Combine(_root, "bin", "private.key"), "never copy");
        Put(Path.Combine(_root, "guiConfigs", "guiNConfig.json"), "never copy");
    }

    [After(Test)]
    public void Cleanup()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    // A fake core checks the staged inputs, without running a VPN or binding a port.
    private void Check(ProcessStartInfo info)
    {
        if (!info.ArgumentList.SequenceEqual(["run", "-test", "-c", Path.Combine(Scratch, "config.json")]) ||
            info.WorkingDirectory != Scratch || info.FileName != Path.Combine(Scratch, "xray.exe") ||
            !info.RedirectStandardOutput || !info.RedirectStandardError || info.UseShellExecute || !info.CreateNoWindow ||
            info.Environment["XRAY_LOCATION_ASSET"] != Scratch || info.Environment["XRAY_LOCATION_CERT"] != Scratch ||
            info.Environment.ContainsKey("XRAY_LOCATION_CONFDIR") ||
            Directory.GetFileSystemEntries(Scratch).Length != 4 ||
            File.ReadAllText(info.FileName) != "installed" ||
            File.ReadAllText(info.ArgumentList[3]) != File.ReadAllText(Config) ||
            File.ReadAllText(Path.Combine(Scratch, "geoip.dat")) != "private" ||
            File.ReadAllText(Path.Combine(Scratch, "geosite.dat")) != "ru-blocked")
        {
            throw new InvalidDataException("private test data");
        }
    }

    [Test]
    public async Task KeepsInstalledCoreAndRussianRoutesAndUsesPackagedMissingGeoip()
    {
        var ran = false;
        UpdateProfile.Validate(_root, Stage, Scratch, "xray", Hash, info =>
        {
            Check(info);
            ran = true;
        });
        await ran.Should().BeTrue();
        await Directory.Exists(Scratch).Should().BeFalse();
        await File.ReadAllText(Geo).Should().BeEqualTo("ru-blocked");
        await File.ReadAllText(PackageGeo).Should().BeEqualTo("default");
    }

    [Test]
    public async Task MissingRuBlockedCannotBeMaskedByGoodDataInThePackage()
    {
        Put(Geo, "default");
        Put(PackageGeo, "ru-blocked");
        var ran = false;
        await Assert.That(() => UpdateProfile.Validate(_root, Stage, Scratch, "xray", Hash, info =>
        {
            ran = true;
            Check(info);
        })).Throws<InvalidDataException>();
        await ran.Should().BeTrue();
        await Directory.Exists(Scratch).Should().BeFalse();
        await File.ReadAllText(Geo).Should().BeEqualTo("default");
    }

    [Test]
    public async Task RefusesChangedConfigUnsupportedCoresAndExternalFilesBeforeRunning()
    {
        var hash = Hash;
        var ran = false;
        void Validate(string core, string digest) => UpdateProfile.Validate(_root, Stage, Scratch, core, digest, _ => ran = true);
        Put(Config, """{"inbounds":[]}""");
        await Assert.That(() => Validate("xray", hash)).Throws<InvalidDataException>();
        await Assert.That(() => Validate("unknown", Hash)).Throws<InvalidDataException>();
        Put(Config, """{"routing":{"rules":[{"domain":["ext:../unrelated.dat:private"]}]}}""");
        await Assert.That(() => Validate("xray", Hash)).Throws<InvalidDataException>();
        await ran.Should().BeFalse();
        await Directory.Exists(Scratch).Should().BeFalse();
    }

    [Test]
    public async Task ACoreLogDoesNotForbidUpdatesAndIsNotWrittenByTheCheck()
    {
        Put(Config, """{"log":{"loglevel":"warning","access":"C:\\V2pn\\guiLogs\\Vaccess.txt","error":"C:\\V2pn\\guiLogs\\Verror.txt"},"routing":{"rules":[]}}""");
        string? tested = null;
        UpdateProfile.Validate(_root, Stage, Scratch, "xray", Hash, info => tested = File.ReadAllText(info.ArgumentList[3]));
        await tested!.Should().NotContain("guiLogs");
        await tested!.Should().Contain("routing");
        await File.ReadAllText(Config).Should().Contain("Vaccess");
    }

    [Test]
    public async Task ListsOfThePersonsOwnAreCheckedToo()
    {
        Put(Config, """{"routing":{"rules":[{"domain":["ext:my-lists.dat:work"]}]}}""");
        Put(Path.Combine(_root, "bin", "my-lists.dat"), "work");
        string? copied = null;
        UpdateProfile.Validate(_root, Stage, Scratch, "xray", Hash,
            _ => copied = File.ReadAllText(Path.Combine(Scratch, "my-lists.dat")));
        await copied.Should().BeEqualTo("work");
        await Directory.Exists(Scratch).Should().BeFalse();
    }

    [Test]
    public async Task NeverReusesOrDeletesAnExistingFolder()
    {
        var sentinel = Path.Combine(Scratch, "keep");
        Put(sentinel, "owner");
        await Assert.That(() => UpdateProfile.Validate(_root, Stage, Scratch, "xray", Hash, Check)).Throws<InvalidDataException>();
        await File.ReadAllText(sentinel).Should().BeEqualTo("owner");
    }

    [Test]
    public async Task RefusesLinkedGeoData()
    {
        File.Delete(Geo);
        Put(PackageGeo, "ru-blocked");
        try
        {
            File.CreateSymbolicLink(Geo, PackageGeo);
        }
        catch (UnauthorizedAccessException) when (OperatingSystem.IsWindows()) { return; }
        catch (IOException) when (OperatingSystem.IsWindows()) { return; }
        var ran = false;
        await Assert.That(() => UpdateProfile.Validate(_root, Stage, Scratch, "xray", Hash, _ => ran = true))
            .Throws<InvalidDataException>();
        await ran.Should().BeFalse();
        await Directory.Exists(Scratch).Should().BeFalse();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ChildFailureOrTimeoutRemovesScratchAndDoesNotLogOutput(bool stall)
    {
        var timedOut = false;
        var refused = false;
        void Run(ProcessStartInfo info)
        {
            var windows = OperatingSystem.IsWindows();
            info.FileName = windows ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : "/bin/sh";
            info.ArgumentList.Clear();
            if (windows)
            {
                info.ArgumentList.Add("/d");
            }
            info.ArgumentList.Add(windows ? "/c" : "-c");
            info.ArgumentList.Add(stall
                ? (windows ? "set /p answer=" : "read answer")
                : (windows ? "echo private-test-output 1>&2 & exit /b 17" : "echo private-test-output >&2; exit 17"));
            info.RedirectStandardInput = true;
            try
            {
                UpdateProfile.Run(info, TimeSpan.FromMilliseconds(stall ? 350 : 5000));
            }
            catch (TimeoutException) { timedOut = true; throw; }
            catch (InvalidDataException) { refused = true; throw; }
        }

        string? error = null;
        try
        {
            UpdateProfile.Validate(_root, Stage, Scratch, "xray", Hash, Run);
        }
        catch (InvalidDataException ex)
        {
            error = ex.ToString();
        }
        await timedOut.Should().BeEqualTo(stall);
        await refused.Should().BeEqualTo(!stall);
        await Directory.Exists(Scratch).Should().BeFalse();
        await (error != null && !error.Contains("private-test-output")).Should().BeTrue();
    }
}
