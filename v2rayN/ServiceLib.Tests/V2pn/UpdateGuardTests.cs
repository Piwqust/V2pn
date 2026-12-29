extern alias AmazToolAssembly;

using System.IO.Compression;
using AmazToolAssembly::AmazTool;
using Plan = AmazToolAssembly::ServiceLib.V2pnUpdatePlan;

namespace ServiceLib.Tests.V2pn;

public class UpdateGuardTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "v2pn-guard-" + Guid.NewGuid().ToString("N"));
    private string Settings => Path.Combine(_root, "guiConfigs", "guiNConfig.json");
    private string Config => Path.Combine(_root, "binConfigs", "config.json");

    [After(Test)]
    public void Clean()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static void Put(string f, string contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(f)!);
        File.WriteAllText(f, contents);
    }

    private Plan Original(bool connected = true)
    {
        Put(Settings, $$$$"""
            {"UiItem":{},"SpeedTestItem":{"SpeedPingTestUrl":"https://probe.invalid/generate_204"},
             "IndexId":"original","Inbound":[{"AllowLANConn":true,"LocalPort":23011}],
             "SystemProxyItem":{"SysProxyType":{{{{(connected ? 1 : 0)}}}}},"TunModeItem":{"EnableTun":false}}
            """);
        Put(Config, """{"routing":{"rules":[]}}""");
        return new(connected, 23011, true, true, connected ? 1 : 0, false, "https://probe.invalid/generate_204", "xray",
            Plan.HashFile(Config), Plan.HashId("original"), connected ? 70 : 0, 0);
    }

    private Installer Stage()
    {
        var installer = new Installer(_root, _ => { });
        Put(installer.AppExecutable(), "old");
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Entry(string path, string value)
            {
                using var writer = new StreamWriter(archive.CreateEntry("V2pn/" + path).Open());
                writer.Write(value);
            }
            Entry(Path.GetFileName(installer.AppExecutable()), "new");
            Entry("bin/geosite.dat", "incompatible");
            Entry("new-only.dat", "temporary");
        }
        buffer.Position = 0;
        installer.Stage(buffer);
        return installer;
    }

    [Test]
    public async Task FirstUpgradeRequiresAnActiveOwnedProxyAndReadsTheExistingLanPolicy()
    {
        var original = Original();
        var plan = InstallFlow.ReadActiveProfile(_root, port => port == original.Port ? 70 : 0);
        await plan.Should().BeEqualTo(original);
        await Assert.That(() => InstallFlow.ReadActiveProfile(_root, _ => 0)).Throws<InvalidDataException>();
        Put(Settings, File.ReadAllText(Settings).Replace("\"SysProxyType\":1", "\"SysProxyType\":0"));
        await Assert.That(() => InstallFlow.ReadActiveProfile(_root, _ => 70)).Throws<InvalidDataException>();
    }

    private sealed class BlockingReader(ManualResetEventSlim release) : TextReader
    {
        public override string? ReadLine()
        {
            release.Wait(TimeSpan.FromSeconds(4));
            return "late";
        }
    }

    [Test]
    public async Task UnresponsiveParentCannotLockTheInstaller()
    {
        using var release = new ManualResetEventSlim();
        try
        {
            var reader = TextReader.Synchronized(new BlockingReader(release));
            await Assert.That(() => UpdateTrial.ReadReply(reader, TimeSpan.FromMilliseconds(100)))
                .Throws<TimeoutException>();
        }
        finally { release.Set(); }
    }

    [Test]
    public async Task WireFormatAgreesAcrossBothAssemblies()
    {
        var source = Original();
        var plan = V2pnUpdatePlan.Decode(source.Encode());
        await Plan.Decode(plan.Encode()).Should().BeEqualTo(source);
        await Assert.That(() => Plan.Decode((source with { CorePid = 0 }).Encode())).Throws<InvalidDataException>();
        await Assert.That(() => Plan.Decode((source with { ConfigHash = "" }).Encode())).Throws<InvalidDataException>();
        await Assert.That(() => Plan.Decode((source with { Core = "unknown" }).Encode())).Throws<InvalidDataException>();
    }

    [Test]
    public async Task RejectsDriftBeforeExitAndDetectsAnAutomaticDisconnectAfterStart()
    {
        var plan = Original();
        await UpdateState.Matches(_root, plan, true).Should().BeTrue();
        await UpdateState.Matches(_root, plan with { Lan = false }, true).Should().BeFalse();
        await UpdateState.Matches(_root, plan with { Port = 23012 }, false).Should().BeFalse();
        await UpdateState.Matches(_root, plan with { Tun = true }, false).Should().BeFalse();
        await UpdateState.Matches(_root, plan with { ProxyType = 2 }, false).Should().BeFalse();
        await UpdateState.Matches(_root, plan with { ServerHash = Plan.HashId("changed") }, false).Should().BeFalse();
        File.AppendAllText(Config, " ");
        await UpdateState.Matches(_root, plan, true).Should().BeFalse();
        // The new client regenerates its config; only the old client must match byte for byte.
        await UpdateState.Matches(_root, plan, false).Should().BeTrue();
        _ = Original(false);
        await UpdateState.Matches(_root, plan, false).Should().BeFalse();
        File.WriteAllText(Settings, "broken");
        await UpdateState.Matches(_root, plan, false).Should().BeFalse();
    }

    [Test]
    public async Task ARejectedConfigNeverAsksTheServingAppToClose()
    {
        var plan = Original();
        var installer = Stage();
        var replies = new StringWriter();
        // The staged copy has no Xray executable. The serving instance must never receive Ready.
        await Assert.That(() => UpdateTrial.Prepare(installer, plan, new StringReader("proceed"), replies,
            () => true, () => true)).Throws<InvalidDataException>();
        await replies.ToString().Should().BeEmpty();
        await File.ReadAllText(installer.AppExecutable()).Should().BeEqualTo("old");
        await installer.RecoveryRequired.Should().BeFalse();
    }

    [Test]
    public async Task RequiresAnExplicitHandoffAndKeepsDisconnectedClientsOffline()
    {
        var plan = Original(false) with { ConfigHash = "", Core = "" };
        File.Delete(Config);
        var installer = Stage();
        var replies = new StringWriter();
        void Prepare(string input) => UpdateTrial.Prepare(installer, plan, new StringReader(input), replies,
            () => true, () => throw new InvalidOperationException("No offline probes"));
        await Assert.That(() => Prepare("")).Throws<InvalidOperationException>();
        await replies.ToString().Contains(Plan.Armed).Should().BeFalse();
        Prepare(Plan.Proceed);
        await replies.ToString().Contains(Plan.Armed).Should().BeTrue();
        await File.ReadAllText(installer.AppExecutable()).Should().BeEqualTo("old");
    }

    [Test]
    public async Task ATunnelOrAnotherCoreIsUpdatedByTheTrialAlone()
    {
        var plan = Original() with { Core = Plan.OtherCore, Tun = true, ProxyType = 0 };
        Put(Settings, File.ReadAllText(Settings).Replace("\"EnableTun\":false", "\"EnableTun\":true").Replace("\"SysProxyType\":1", "\"SysProxyType\":0"));
        await Plan.Decode(plan.Encode()).Should().BeEqualTo(plan);
        await plan.SystemProxy.Should().BeFalse();
        await UpdateState.Matches(_root, plan, true).Should().BeTrue();
        var replies = new StringWriter();
        var asked = false;
        // Nothing to try beside the running tunnel, but the connection it has now is still checked.
        UpdateTrial.Prepare(Stage(), plan, new StringReader(Plan.Proceed), replies, () => true, () => asked = true);
        await asked.Should().BeTrue();
        await replies.ToString().Contains(Plan.Armed).Should().BeTrue();
        await Assert.That(() => UpdateTrial.Prepare(new Installer(_root, _ => { }), plan, new StringReader(Plan.Proceed),
            new StringWriter(), () => true, () => false)).Throws<InvalidOperationException>();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TrialPreservesOrRestoresFilesAndTheWholeProfile(bool good)
    {
        var plan = Original();
        var db = Path.Combine(_root, "guiConfigs", "guiNDB.db");
        var geo = Path.Combine(_root, "bin", "geosite.dat");
        Put(db, "original database");
        Put(db + "-wal", "original WAL");
        Put(geo, "custom ru-blocked");
        var installer = Stage();
        installer.SaveState();
        installer.Swap();
        await File.ReadAllText(geo).Should().BeEqualTo("custom ru-blocked");
        await installer.RecoveryRequired.Should().BeTrue();

        Put(db, "migrated");
        File.Delete(db + "-wal");
        if (!good)
        {
            Put(db + "-shm", "stale");
            Put(geo, "wrong");
            Put(Config, "replaced");
            Put(Settings, "{}");
        }
        var time = TimeSpan.Zero;
        var aliveButOffline = UpdateTrial.Healthy(true, () => false,
            _ => UpdateState.Matches(_root, plan, false) && good, () => time, duration => time += duration);
        if (aliveButOffline) installer.Commit();
        else installer.Rollback();

        await aliveButOffline.Should().BeEqualTo(good);
        await installer.RecoveryRequired.Should().BeFalse();
        await File.ReadAllText(installer.AppExecutable()).Should().BeEqualTo(good ? "new" : "old");
        await File.ReadAllText(db).Should().BeEqualTo(good ? "migrated" : "original database");
        await File.Exists(db + "-wal").Should().BeEqualTo(!good);
        await File.Exists(db + "-shm").Should().BeFalse();
        await File.Exists(Path.Combine(_root, "new-only.dat")).Should().BeEqualTo(good);
        await File.ReadAllText(geo).Should().BeEqualTo("custom ru-blocked");
        await UpdateState.Matches(_root, plan, true).Should().BeTrue();
    }

    [Test]
    public async Task NoCommitOnTransientSuccessExitOrTimeout()
    {
        bool Run(bool connected, Func<double, bool> died, Func<double, bool> signal)
        {
            var clock = TimeSpan.Zero;
            return UpdateTrial.Healthy(connected, () => died(clock.TotalSeconds), _ => signal(clock.TotalSeconds),
                () => clock, wait => clock += wait);
        }

        await Run(true, _ => false, seconds => seconds >= 4).Should().BeTrue();
        await Run(true, _ => false, seconds => seconds < 3).Should().BeFalse();
        await Run(true, seconds => seconds >= 3, _ => true).Should().BeFalse();
        await Run(true, _ => false, _ => false).Should().BeFalse();
        await Run(false, _ => false, _ => throw new InvalidOperationException()).Should().BeTrue();
        await Run(false, seconds => seconds >= 3, _ => true).Should().BeFalse();
    }
}
