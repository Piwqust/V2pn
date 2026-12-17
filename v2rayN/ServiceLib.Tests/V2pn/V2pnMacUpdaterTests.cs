extern alias AmazToolAssembly;

namespace ServiceLib.Tests.V2pn;

/// <summary>
/// How V2pn starts its updater. On a Mac the updater must not run from inside the bundle it swaps: it reads late parts of
/// itself from its own path, which is then the new version's file (every Mac copy up to 1.7.0 failed to install 1.8.0).
/// </summary>
public class V2pnMacUpdaterTests
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "v2pn-macupdater-" + Guid.NewGuid().ToString("N"));

    [After(Test)]
    public void Cleanup()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    private string Bundle => Path.Combine(_dir, "Applications", "V2pn.app");
    private string BundleMacOS => Path.Combine(Bundle, "Contents", "MacOS");
    private string RunRoot => Path.Combine(_dir, "tmp", "v2pn-updater");

    private static void Write(string file, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }

    [Test]
    public async Task OnAMac_TheUpdaterRunsFromACopyOutsideTheBundle_AndIsToldWhichBundle()
    {
        Write(Path.Combine(BundleMacOS, V2pnAppUpdater.MacUpdater), "this version's updater");
        Write(Path.Combine(BundleMacOS, "AmazTool"), "1.8.0's updater, for the copies up to 1.8.0");

        var run = V2pnAppUpdater.PrepareUpdater(BundleMacOS, macOS: true, RunRoot);

        await run.HasValue.Should().BeTrue();
        await run!.Value.Root.Should().BeEqualTo(Bundle);
        await run.Value.Program.StartsWith(RunRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal).Should().BeTrue();
        await run.Value.Program.StartsWith(Bundle, StringComparison.Ordinal).Should().BeFalse();
        await File.ReadAllText(run.Value.Program).Should().BeEqualTo("this version's updater");
    }

    [Test]
    public async Task OnAMac_ABundleWithoutTheNewUpdater_RunsAmazToolWhereItIs()
    {
        var amazTool = Path.Combine(BundleMacOS, Utils.GetExeName("AmazTool"));
        Write(amazTool, "an older updater");

        var run = V2pnAppUpdater.PrepareUpdater(BundleMacOS, macOS: true, RunRoot);

        await run.Should().BeEqualTo((amazTool, (string?)null));
        await Directory.Exists(RunRoot).Should().BeFalse();
    }

    [Test]
    public async Task Elsewhere_AmazToolRunsWhereItIs()
    {
        var app = Path.Combine(_dir, "V2pn");
        var amazTool = Path.Combine(app, Utils.GetExeName("AmazTool"));
        Write(amazTool, "updater");
        Write(Path.Combine(app, V2pnAppUpdater.MacUpdater), "not used outside a Mac bundle");

        await V2pnAppUpdater.PrepareUpdater(app, macOS: false, RunRoot).Should().BeEqualTo((amazTool, (string?)null));
        // A Mac folder that is not a bundle (a test copy) has nothing to be swapped from under it either.
        await V2pnAppUpdater.PrepareUpdater(app, macOS: true, RunRoot).Should().BeEqualTo((amazTool, (string?)null));
        await V2pnAppUpdater.PrepareUpdater(Path.Combine(_dir, "empty"), macOS: false, RunRoot).Should().BeNull();
    }

    [Test]
    public async Task CopiesFromEarlierUpdates_AreCleared_ButNotOneThatMayStillRun()
    {
        Write(Path.Combine(BundleMacOS, V2pnAppUpdater.MacUpdater), "updater");
        var old = Path.Combine(RunRoot, "old");
        var recent = Path.Combine(RunRoot, "recent");
        Write(Path.Combine(old, V2pnAppUpdater.MacUpdater), "updater");
        Write(Path.Combine(recent, V2pnAppUpdater.MacUpdater), "updater");
        Directory.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-1));

        V2pnAppUpdater.PrepareUpdater(BundleMacOS, macOS: true, RunRoot);

        await Directory.Exists(old).Should().BeFalse();
        await Directory.Exists(recent).Should().BeTrue();
        await Directory.GetDirectories(RunRoot).Length.Should().BeEqualTo(2);
    }

    [Test]
    public async Task MacBundle_IsTheAppAroundContentsMacOS()
    {
        await V2pnAppUpdater.MacBundle(BundleMacOS).Should().BeEqualTo(Bundle);
        await V2pnAppUpdater.MacBundle(BundleMacOS + Path.DirectorySeparatorChar).Should().BeEqualTo(Bundle);
        await V2pnAppUpdater.MacBundle(Path.Combine(_dir, "V2pn", "Contents", "MacOS")).Should().BeNull();
        await V2pnAppUpdater.MacBundle(Path.Combine(_dir, "V2pn")).Should().BeNull();
    }

    [Test]
    public async Task TheUpdater_TakesTheAppFromItsArguments()
    {
        await AmazToolAssembly::AmazTool.Program.RootArgument(["install", "V2pn-1.8.1.zip", "42", "--root", "/Applications/V2pn.app"])
            .Should().BeEqualTo("/Applications/V2pn.app");
        // What every V2pn up to 1.8.0 passes: the app is the one the updater runs from.
        await AmazToolAssembly::AmazTool.Program.RootArgument(["install", "V2pn-1.8.1.zip", "42"]).Should().BeNull();
        await AmazToolAssembly::AmazTool.Program.RootArgument(["install", "V2pn-1.8.1.zip", "42", "--root"]).Should().BeNull();
    }
}
