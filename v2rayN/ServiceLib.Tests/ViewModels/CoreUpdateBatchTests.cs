using ServiceLib.ViewModels;

namespace ServiceLib.Tests.ViewModels;

public class CoreUpdateBatchTests
{
    [Test]
    public async Task NoUpdateOrRejectedDownloadLeavesTheConnectionAlone()
    {
        var batch = new CoreUpdateBatch();
        var calls = 0;
        var existing = Path.GetTempFileName();
        try
        {
            batch.OnCoreDownload(ECoreType.Xray, false, "up to date");
            batch.OnCoreDownload(ECoreType.sing_box, false, existing);
            batch.OnCoreDownload(ECoreType.Xray, true, existing + ".missing");
            batch.OnCoreDownload(ECoreType.v2rayN, true, existing);
            await batch.ApplyAsync(() => Task.FromResult(++calls), (_, _) => Task.FromResult(++calls), () => calls++);
            await calls.Should().BeEqualTo(0);
        }
        finally
        {
            File.Delete(existing);
        }
    }

    [Test]
    public async Task APartialSuccessWaitsForStopAndReloadsOnlyOnce()
    {
        var batch = new CoreUpdateBatch { GeoChanged = true };
        var archive = Path.GetTempFileName();
        try
        {
            var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var events = new List<string>();
            batch.OnCoreDownload(ECoreType.Xray, true, archive);
            batch.OnCoreDownload(ECoreType.sing_box, false, "no trusted digest");
            var update = batch.ApplyAsync(() =>
            {
                events.Add("stop");
                return stopped.Task;
            }, (type, _) =>
            {
                events.Add(type.ToString());
                return Task.CompletedTask;
            }, () => events.Add("reload"));

            await string.Join(",", events).Should().BeEqualTo("stop");
            stopped.SetResult();
            await update;
            await string.Join(",", events).Should().BeEqualTo("stop,Xray,reload");
        }
        finally
        {
            File.Delete(archive);
        }
    }

    [Test]
    public async Task AFailedInstallStillRequestsRecovery()
    {
        var batch = new CoreUpdateBatch();
        var archive = Path.GetTempFileName();
        try
        {
            batch.OnCoreDownload(ECoreType.Xray, true, archive);
            var reloads = 0;
            var failed = false;
            try
            {
                await batch.ApplyAsync(() => Task.CompletedTask, (_, _) => throw new IOException("unpack"), () => reloads++);
            }
            catch (IOException)
            {
                failed = true;
            }
            await failed.Should().BeTrue();
            await reloads.Should().BeEqualTo(1);
        }
        finally
        {
            File.Delete(archive);
        }
    }

    [Test]
    public async Task OnlyChangedGeoOrSrsContentsNeedAReload()
    {
        var bin = Directory.CreateTempSubdirectory("v2pn-update-");
        try
        {
            var path = Path.Combine(bin.FullName, "geoip.dat");
            File.WriteAllText(path, "old");
            var before = CoreUpdateBatch.GeoHashes(bin.FullName);
            File.WriteAllText(path, "old");
            await CoreUpdateBatch.ListsChanged(before, bin.FullName).Should().BeFalse();
            File.WriteAllText(path, "new");
            await CoreUpdateBatch.ListsChanged(before, bin.FullName).Should().BeTrue();
            before = CoreUpdateBatch.GeoHashes(bin.FullName);
            var rules = bin.CreateSubdirectory("srss");
            File.WriteAllText(Path.Combine(rules.FullName, "geosite-test.srs"), "rules");
            var batch = new CoreUpdateBatch { GeoChanged = CoreUpdateBatch.ListsChanged(before, bin.FullName) };
            var events = new List<string>();
            await batch.ApplyAsync(() => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                () => events.Add("reload"));
            await events.Count.Should().BeEqualTo(1);
        }
        finally
        {
            bin.Delete(true);
        }
    }
}
