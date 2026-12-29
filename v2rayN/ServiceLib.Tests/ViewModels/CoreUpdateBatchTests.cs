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
            batch.OnCoreDownload(ECoreType.mihomo, true, existing); // Missing trusted digest.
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
            var stopping = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var events = new List<string>();
            batch.OnCoreDownload(ECoreType.Xray, true, archive, V2pnGeoMirror.Sha256(archive));
            batch.OnCoreDownload(ECoreType.sing_box, false, "no trusted digest");
            var update = batch.ApplyAsync(() =>
            {
                events.Add("stop");
                stopping.SetResult();
                return stopped.Task;
            }, (type, _) =>
            {
                events.Add(type.ToString());
                return Task.CompletedTask;
            }, () => events.Add("reload"));

            try
            {
                await stopping.Task.WaitAsync(TimeSpan.FromSeconds(10));
                await string.Join(",", events).Should().BeEqualTo("stop");
            }
            finally
            {
                stopped.TrySetResult();
                await update;
            }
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
            batch.OnCoreDownload(ECoreType.Xray, true, archive, V2pnGeoMirror.Sha256(archive));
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
    public async Task ChangedAfterPreflightIsRejectedBeforeStopEvenWhenLengthMatches()
    {
        var archive = Path.GetTempFileName();
        try
        {
            File.WriteAllText(archive, "original");
            var events = new List<string>();
            var batch = new CoreUpdateBatch { Rejected = _ => { events.Add("reject"); return Task.CompletedTask; } };
            batch.OnCoreDownload(ECoreType.Xray, true, archive, V2pnGeoMirror.Sha256(archive));
            await batch.ValidateAsync((_, _) => { events.Add("validate"); return Task.FromResult(true); });
            File.WriteAllText(archive, "replaced");
            await batch.ApplyAsync(() => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                () => events.Add("reload"));
            await string.Join(",", events).Should().BeEqualTo("validate,reject");
        }
        finally { File.Delete(archive); }
    }

    [Test]
    public async Task AnArchiveChangedWhileStoppingCanNeverReachInstallation()
    {
        var archive = Path.GetTempFileName();
        try
        {
            File.WriteAllText(archive, "original");
            var batch = new CoreUpdateBatch();
            batch.OnCoreDownload(ECoreType.Xray, true, archive, V2pnGeoMirror.Sha256(archive));
            var reloaded = false;
            string? installed = null;
            await batch.ApplyAsync(() =>
            {
                try { File.WriteAllText(archive, "replaced"); }
                catch (IOException) { /* Windows denies the write while the batch holds its read handle. */ }
                return Task.CompletedTask;
            }, (_, path) => { installed = File.ReadAllText(path); return Task.CompletedTask; }, () => reloaded = true);
            await (installed is null or "original").Should().BeTrue();
            await reloaded.Should().BeTrue();
        }
        finally { File.Delete(archive); }
    }

    [Test]
    public async Task IdenticalAliasAndDriverCanSkipRestartButAChangedOrMissingDriverCannot()
    {
        var root = Directory.CreateTempSubdirectory("v2pn-identical-");
        try
        {
            var staged = root.CreateSubdirectory("stage").FullName;
            var live = root.CreateSubdirectory("installed").FullName;
            string[] names = ["preferred.exe", "fallback.exe"];
            File.WriteAllText(Path.Combine(staged, names[1]), "core");
            File.WriteAllText(Path.Combine(live, names[0]), "core");
            File.WriteAllText(Path.Combine(staged, "wintun.dll"), "same");
            var driver = Path.Combine(live, "wintun.dll");
            await CoreUpdateBatch.AlreadyInstalled(staged, live, names).Should().BeFalse();
            File.WriteAllText(driver, "same");
            await CoreUpdateBatch.AlreadyInstalled(staged, live, names).Should().BeTrue();
            File.WriteAllText(driver, "diff");
            await CoreUpdateBatch.AlreadyInstalled(staged, live, names).Should().BeFalse();
        }
        finally { root.Delete(true); }
    }

    [Test]
    public async Task ProtectionEnabledDuringVerificationPreventsEvenAGeoReload()
    {
        var archive = Path.GetTempFileName();
        try
        {
            var batch = new CoreUpdateBatch { GeoChanged = true };
            batch.OnCoreDownload(ECoreType.Xray, true, archive, V2pnGeoMirror.Sha256(archive));
            var changes = 0;
            await batch.ApplyAsync(() => Task.FromResult(++changes), (_, _) => Task.FromResult(++changes),
                () => changes++, () => true);
            await changes.Should().BeEqualTo(0);
        }
        finally { File.Delete(archive); }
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
