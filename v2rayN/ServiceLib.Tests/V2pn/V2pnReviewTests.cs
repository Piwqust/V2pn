using System.Net;
using ServiceLib.Tests.CoreConfig;
using ServiceLib.ViewModels;

namespace ServiceLib.Tests.V2pn;

/// <summary>What the review of 1.10.1-1.10.6 found, each as the person met it.</summary>
[NotInParallel]
public class V2pnReviewTests
{
    // A stand-in for a core: prints what a real one says and ends with its code.
    private static async Task<V2pnPreflightResult> CheckAgainst(string script, TimeSpan? limit = null)
    {
        var folder = Directory.CreateTempSubdirectory("v2pn-preflight-");
        try
        {
            var config = Path.Combine(folder.FullName, "config.json");
            await File.WriteAllTextAsync(config, "{}");
            var core = Path.Combine(folder.FullName, OperatingSystem.IsWindows() ? "core.cmd" : "core.sh");
            await File.WriteAllTextAsync(core, OperatingSystem.IsWindows() ? "@echo off\r\n" + script : "#!/bin/sh\n" + script);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(core, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
            return await V2pnCorePreflight.CheckAsync(ECoreType.Xray, core, config, default, limit);
        }
        finally
        {
            for (var i = 0; ; i++)
            {
                try { folder.Delete(true); break; }
                catch (Exception ex) when (i < 20 && ex is IOException or UnauthorizedAccessException) { await Task.Delay(100); }
            }
        }
    }

    [Test]
    public async Task ARefusalOfThePreflightKeepsTheReasonOfTheCore()
    {
        // Word for word what Xray said on the owner's computer after its rule lists were replaced.
        const string said = "Failed to start: main: failed to load config files: [config.json] - infra/conf: failed to build routing "
            + "configuration - common/geodata: illegal domain rule: geosite:ru-blocked - failed to check code RU-BLOCKED from geosite.dat - EOF";
        var refused = await CheckAgainst(OperatingSystem.IsWindows() ? $"echo {said}\r\nexit /b 23\r\n" : $"echo '{said}'\nexit 23\n");
        await refused.Accepted.Should().BeFalse();
        await refused.TimedOut.Should().BeFalse();
        await refused.Error!.Kind.Should().BeEqualTo(EV2pnCoreErrorKind.RuleList);
        await refused.Error.Line.Should().Contain("ru-blocked");

        var accepted = await CheckAgainst(OperatingSystem.IsWindows() ? "echo Configuration OK.\r\nexit /b 0\r\n" : "echo OK\nexit 0\n");
        await accepted.Accepted.Should().BeTrue();
    }

    [Test]
    public async Task AChainThatEndsWithEofNamesTheListItIsAbout()
    {
        var error = V2pnCoreError.Read(["Failed to start: main: failed to load config files: [C:\\V2pn\\binConfigs\\preflight.json] > infra/conf: failed to build "
            + "routing configuration > infra/conf: invalid field rule > common/geodata: illegal domain rule: geosite:ru-blocked > "
            + "common/geodata: failed to check code RU-BLOCKED from geosite.dat > EOF"])!;
        await error.Kind.Should().BeEqualTo(EV2pnCoreErrorKind.RuleList);
        await error.Line.Should().BeEqualTo("failed to check code RU-BLOCKED from geosite.dat: EOF");
    }

    [Test]
    public async Task ASlowPreflightIsNotARefusal()
    {
        var slow = await CheckAgainst(OperatingSystem.IsWindows() ? "ping -n 30 127.0.0.1 >nul\r\n" : "sleep 30\n", TimeSpan.FromMilliseconds(400));
        await slow.Accepted.Should().BeTrue();
        await slow.TimedOut.Should().BeTrue();
    }

    private static V2pnLanAdapter Adapter(string address, string? key) => new("lan", IPAddress.Parse(address), 24, key);

    [Test]
    public async Task OneSilentAnswerOfTheRouterDoesNotCutTheLanStreams()
    {
        var bound = IPAddress.Parse("192.168.1.5");
        await V2pnLanRelay.Judge([Adapter("192.168.1.5", "home")], "home", bound).Should().BeEqualTo(V2pnLanRelay.Verdict.Open);
        await V2pnLanRelay.Judge([Adapter("192.168.1.5", null)], "home", bound).Should().BeEqualTo(V2pnLanRelay.Verdict.Wait);
        await V2pnLanRelay.Judge(null, "home", bound).Should().BeEqualTo(V2pnLanRelay.Verdict.Wait);
        // Another router, another address, or nothing open yet: the port stays shut.
        await V2pnLanRelay.Judge([Adapter("192.168.1.5", "cafe")], "home", bound).Should().BeEqualTo(V2pnLanRelay.Verdict.Close);
        await V2pnLanRelay.Judge([Adapter("192.168.7.5", null)], "home", bound).Should().BeEqualTo(V2pnLanRelay.Verdict.Close);
        await V2pnLanRelay.Judge([Adapter("192.168.1.5", null)], "home", null).Should().BeEqualTo(V2pnLanRelay.Verdict.Close);
        await V2pnLanRelay.Judge(null, "home", null).Should().BeEqualTo(V2pnLanRelay.Verdict.Close);
    }

    [Test]
    public async Task RollbackKeepsProviderTabsAndTheSourceOfTheRuleLists()
    {
        var dir = Directory.CreateTempSubdirectory("v2pn-rollback-");
        V2pnBackups.TestFolder.Value = dir.FullName;
        try
        {
            var path = Path.Combine(dir.FullName, Global.ConfigFileName);
            var old = new Config { UiItem = new() { V2pnBlockAds = true }, Inbound = [new() { LocalPort = 10808 }], ConstItem = new() };
            File.WriteAllText(path, JsonUtils.Serialize(old, true, true));
            await V2pnBackups.Capture().Should().BeTrue();
            var name = V2pnBackups.List().Single();

            var current = new Config
            {
                UiItem = new() { V2pnCameFrom = ["demo"], V2pnTab = "demo", V2pnMarker = "demo", V2pnPartnerRoutesOffered = ["demo"] },
                Inbound = [new() { LocalPort = 10808 }],
                ConstItem = new() { GeoSourceUrl = Global.GeoFilesSources[1], SrsSourceUrl = "srs", RouteRulesTemplateSourceUrl = "rules" },
            };
            File.WriteAllText(path, JsonUtils.Serialize(current, true, true));
            V2pnBackups.Schedule(name);
            var restored = V2pnBackups.RestoreAtStartup(current);

            await restored.UiItem.V2pnBlockAds.Should().BeTrue();
            await restored.UiItem.V2pnCameFrom!.Single().Should().BeEqualTo("demo");
            await restored.UiItem.V2pnTab.Should().BeEqualTo("demo");
            await restored.UiItem.V2pnMarker.Should().BeEqualTo("demo");
            await restored.UiItem.V2pnPartnerRoutesOffered!.Single().Should().BeEqualTo("demo");
            await restored.ConstItem.GeoSourceUrl.Should().BeEqualTo(Global.GeoFilesSources[1]);
            await restored.ConstItem.SrsSourceUrl.Should().BeEqualTo("srs");
            await restored.ConstItem.RouteRulesTemplateSourceUrl.Should().BeEqualTo("rules");
        }
        finally { V2pnBackups.TestFolder.Value = null; dir.Delete(true); }
    }

    [Test]
    public async Task AFailedFullRestoreIsSaidOnceAndLeavesNoKeysBehind()
    {
        var dir = Directory.CreateTempSubdirectory("v2pn-restore-");
        try
        {
            var target = dir.FullName;
            await V2pnProfileArchive.TakeFailed(target).Should().BeFalse();
            var leftover = Directory.CreateDirectory(V2pnProfileArchive.NewStage(target));
            File.WriteAllText(Path.Combine(leftover.FullName, "guiNDB.db"), "keys");
            // Files of the old profile that could not be put back are the one thing never thrown away.
            var needed = Directory.CreateDirectory(Path.Combine(V2pnProfileArchive.NewStage(target), "previous"));
            File.WriteAllText(Path.Combine(needed.FullName, "guiNDB.db"), "original");
            V2pnProfileArchive.MarkFailed(target);

            await V2pnProfileArchive.TakeFailed(target).Should().BeTrue();
            await V2pnProfileArchive.TakeFailed(target).Should().BeFalse();
            await Directory.Exists(leftover.FullName).Should().BeFalse();
            await File.Exists(Path.Combine(needed.FullName, "guiNDB.db")).Should().BeTrue();
        }
        finally { dir.Delete(true); }
    }

    [Test]
    public async Task ASlipInThePortFieldDoesNotWipeIt()
    {
        CoreConfigTestFactory.BindAppManagerConfig(CoreConfigTestFactory.CreateConfig());
        var vm = new AddServerViewModel(new ProfileItem { IndexId = "one", ConfigType = EConfigType.VLESS, Port = 443 });
        await vm.PortText.Should().BeEqualTo("443");
        vm.PortText = "443a";
        await vm.PortText.Should().BeEqualTo("443a");
        await vm.Port.Should().BeEqualTo(0);
        vm.PortText = "8443";
        await vm.Port.Should().BeEqualTo(8443);
        vm.Port = 443;
        await vm.PortText.Should().BeEqualTo("443");
    }

    [Test]
    public async Task HalfOfTheLanCredentialsIsNamedAndAnEmptyListenersKeyIsAList()
    {
        var half = new InItem { LocalPort = 10808, User = "user", Pass = "" };
        string? message = null;
        try { CoreConfigClashService.AddLanListener(YamlUtils.FromYaml("mixed-port: 10808"), half); }
        catch (InvalidDataException ex) { message = ex.Message; }
        await message.Should().BeEqualTo(V2pnLan.HalfCredentialsMessage);

        var yaml = YamlUtils.FromYaml("mixed-port: 10808\nlisteners:\n");
        CoreConfigClashService.AddLanListener(yaml, new InItem { LocalPort = 10808 });
        await YamlUtils.ToYaml(yaml).Should().Contain("v2pn-lan");
    }

    [Test]
    public async Task TheFirstCustomServerTellsItsIdToTheCaller()
    {
        var asked = new ProfileItem { ConfigType = EConfigType.Custom };
        var vm = new AddServer2ViewModel(asked) { Remarks = "mine" };
        vm.BrowseServer("sample/mine.json");
        await (await vm.TrySaveAsync((item, _) => { item.IndexId = "new-id"; return Task.FromResult(-1); })).Should().BeFalse();
        await string.IsNullOrEmpty(asked.IndexId).Should().BeTrue();
        await (await vm.TrySaveAsync((item, _) => { item.IndexId = "new-id"; return Task.FromResult(0); })).Should().BeTrue();
        await asked.IndexId.Should().BeEqualTo("new-id");
    }

    [Test]
    public async Task TheQuestionBeforeTheWindowHasASafeDefaultOnEverySystem()
    {
        const string message = "a \"quoted\" $(text)";
        foreach (var mac in new[] { true, false })
        {
            foreach (var (program, args) in V2pnRecoveryPrompt.Dialogs(mac, message, "yes", "no"))
            {
                await string.IsNullOrEmpty(program).Should().BeFalse();
                await args.Any(a => a.EndsWith(message, StringComparison.Ordinal)).Should().BeTrue();
            }
        }
    }
}
