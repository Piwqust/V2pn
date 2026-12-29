using System.Text.Json.Nodes;
using ServiceLib.ViewModels;

namespace ServiceLib.Tests.V2pn;

public class V2pnActivityTests
{
    [Test]
    public async Task HistoryDoesNotMixNetworksOrRevealIds()
    {
        var key = V2pnHistory.Key("server-private", "network-private");
        await key.Length.Should().BeEqualTo(24);
        await (key != V2pnHistory.Key("server-private","other")).Should().BeTrue();
        await (key != V2pnHistory.Key("other","network-private")).Should().BeTrue();
        await key.Contains("private").Should().BeFalse();
    }

    [Test]
    public async Task RankPrefersStableToSingleQuickResponse()
    {
        var stable = V2pnQuality.From(Enumerable.Repeat(50,20));
        var one = V2pnQuality.From([3]);
        var flaky = V2pnQuality.From([2,4,0,-1,-1]);
        await (stable.WorkScore > one.WorkScore && one.WorkScore > flaky.WorkScore).Should().BeTrue();
        await flaky.Good.Should().BeEqualTo(2);
        await flaky.Total.Should().BeEqualTo(5);
        await stable.Samples.Length.Should().BeEqualTo(14);
    }

    [Test]
    public async Task RankConsidersTheTailAndDoesNotInventPing()
    {
        var empty = V2pnQuality.From([-1,-1]);
        var measured = V2pnQuality.From(Enumerable.Range(1,100));
        await measured.P95.Should().BeEqualTo(95);
        await empty.Median.Should().BeEqualTo(0);
        await empty.Good.Should().BeEqualTo(0);
    }

    [Test]
    public async Task ProtectionToolIsLimitedToOneHourAndNeedsControl()
    {
        await V2pnControlProtocol.ControlCommands.Contains("protect").Should().BeTrue();
        await V2pnControlProtocol.ReadCommands.Contains("protect").Should().BeFalse();
        foreach (var n in new long[]{-1,0,61,Int64.MaxValue})
        {
            var result=V2pnControlMcp.Request("v2pn_protect_work",new JsonObject { ["minutes"]=n },out var error);
            await (result==null && error!=null).Should().BeTrue();
        }
        var good=V2pnControlMcp.Request("v2pn_protect_work",new JsonObject { ["minutes"]=60L },out _);
        await (good?.Command=="protect").Should().BeTrue();
    }

    [Test]
    public async Task RejectingAStagedBinaryDoesNotStopOrReload()
    {
        var file=Path.GetTempFileName();
        try
        {
            var batch=new CoreUpdateBatch();
            batch.OnCoreDownload(ECoreType.Xray,true,file,V2pnGeoMirror.Sha256(file));
            await batch.ValidateAsync((_,_)=>Task.FromResult(false));
            var changed=false;
            await batch.ApplyAsync(()=>Task.FromResult(changed=true),(_,_)=>Task.FromResult(changed=true),()=>changed=true);
            await changed.Should().BeFalse();
        }
        finally { File.Delete(file); }
    }

    [Test]
    public async Task RestoreKeepsLanPermissionsModeAndHasAnUndo()
    {
        var d=Directory.CreateTempSubdirectory("v2pn-backup-tests-");
        V2pnBackups.TestFolder.Value=d.FullName;
        try
        {
            var current=Path.Combine(d.FullName,Global.ConfigFileName);
            var prior=new Config { IndexId="old", UiItem = new() { V2pnBlockAds = true, V2pnControl=EV2pnControlLevel.Control }, TunModeItem=new(), Inbound=[new() { LocalPort=10000 }] };
            var today=new Config { IndexId="live", UiItem = new() { V2pnTrustedLan="current", V2pnControl=EV2pnControlLevel.Off },
                TunModeItem=new() { EnableTun=true }, Inbound=[new() { LocalPort=10808, AllowLANConn=true }] };
            File.WriteAllText(current, JsonUtils.Serialize(prior,true,true));
            await V2pnBackups.Capture().Should().BeTrue();
            await V2pnBackups.Capture().Should().BeTrue();
            await V2pnBackups.List().Length.Should().BeEqualTo(1);
            var name=V2pnBackups.List().Single();
            File.WriteAllText(current, JsonUtils.Serialize(today,true,true));
            V2pnBackups.Schedule(name);
            V2pnBackups.Schedule(null);
            await V2pnBackups.Waiting.Should().BeFalse();
            V2pnBackups.Schedule(name);
            var restored=V2pnBackups.RestoreAtStartup(today);
            await restored.UiItem.V2pnBlockAds.Should().BeTrue();
            await restored.Inbound.Single().AllowLANConn.Should().BeTrue();
            await restored.Inbound.Single().LocalPort.Should().BeEqualTo(10808);
            await restored.UiItem.V2pnTrustedLan.Should().BeEqualTo("current");
            await restored.IndexId.Should().BeEqualTo("live");
            await restored.TunModeItem.EnableTun.Should().BeTrue();
            await restored.UiItem.V2pnControl.Should().BeEqualTo(EV2pnControlLevel.Off);
            await V2pnBackups.List().Length.Should().BeEqualTo(2);
            await V2pnBackups.Waiting.Should().BeFalse();
            V2pnBackups.Schedule(V2pnBackups.List().Single(n=>n!=name));
            await V2pnBackups.RestoreAtStartup(restored).UiItem.V2pnBlockAds.Should().BeFalse();
        }
        finally { V2pnBackups.TestFolder.Value=null; d.Delete(true); }
    }

    [Test]
    public async Task CorruptSnapshotCannotReplaceActiveSettings()
    {
        var d=Directory.CreateTempSubdirectory("v2pn-corrupt-tests-");
        V2pnBackups.TestFolder.Value=d.FullName;
        try
        {
            var current=Path.Combine(d.FullName,Global.ConfigFileName);
            var config=new Config { UiItem=new(), TunModeItem=new() };
            var source=JsonUtils.Serialize(config,true,true);
            File.WriteAllText(current,source);
            await V2pnBackups.Capture().Should().BeTrue();
            var name=V2pnBackups.List().Single();
            V2pnBackups.Schedule(name);
            File.WriteAllText(Path.Combine(V2pnBackups.Folder,name),"{}");
            var untouched=V2pnBackups.RestoreAtStartup(config);
            await ReferenceEquals(untouched,config).Should().BeTrue();
            await File.ReadAllText(current).Should().BeEqualTo(source);
        }
        finally { V2pnBackups.TestFolder.Value=null; d.Delete(true); }
    }
}
