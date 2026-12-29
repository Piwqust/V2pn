using System.Diagnostics;
using System.Runtime.Versioning;
using ServiceLib;

namespace AmazTool;

internal static partial class InstallFlow
{
    [SupportedOSPlatform("windows")]
    private static void RunGuarded(Installer installer, int pid, TextWriter? reply, string workDir,
        string zip, string version)
    {
        V2pnUpdatePlan plan;
        var armed = false;
        try
        {
            using var owner = Process.GetProcessById(pid);
            if (!IsInstalledApp(owner, installer)) throw new InvalidOperationException();
            var external = reply == null;
            plan = external ? ReadActiveProfile(installer.Root, port => UpdateHealth.XrayOwner(pid, installer.Root, port))
                : V2pnUpdatePlan.Decode(UpdateTrial.ReadReply(Console.In, TimeSpan.FromSeconds(10)));
            using var proceed = external ? new StringReader(V2pnUpdatePlan.Proceed) : null;
            UpdateTrial.Prepare(installer, plan, (TextReader?)proceed ?? Console.In, reply ?? TextWriter.Null,
                () => !owner.HasExited, () => UpdateTrial.Probe(installer, plan, pid, TimeSpan.FromSeconds(5)));
            armed = !external;
            if (external)
                Console.WriteLine("Checks passed. Quit V2pn normally within 60 seconds to proceed. Otherwise no files will change.");
            // A request to install is not permission to kill the serving app. It has to exit on its own.
            if (!owner.WaitForExit(external ? 60_000 : 30_000) || AppIsRunning(installer)) throw new InvalidOperationException();
        }
        catch (Exception ex)
        {
            Log($"Update cancelled before file replacement ({ex.GetType().Name}).");
            installer.DeleteWork();
            if (armed)
            {
                // The app was told to go and is going, only slower than allowed. Nothing was replaced, so the person gets
                // the same version back instead of no V2pn at all.
                for (var i = 0; i < 40 && AppIsRunning(installer); i++) Thread.Sleep(500);
                RestartIfStopped(installer);
            }
            return;
        }

        try
        {
            if (!UpdateState.Matches(installer.Root, plan, checkGenerated: true))
                throw new InvalidOperationException("The selected profile changed while exiting.");
            installer.SaveState();
            if (!UpdateState.Matches(Path.Combine(installer.Work, "settings"), plan, checkGenerated: true)
                || AppIsRunning(installer))
                throw new IOException("The profile changed during backup.");
            installer.Swap();
        }
        catch (Exception ex)
        {
            Log($"Could not install the staged version ({ex.GetType().Name}).");
            Fail(workDir, version, installer, "swap", ex.GetType().Name);
            return;
        }

        var trialId = Guid.NewGuid().ToString("N");
        Process? candidate = null;
        EventWaitHandle? stop = null;
        var healthy = false;
        try
        {
            stop = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\V2pnRollback-" + trialId);
            candidate = Start(installer, trialId);
            var timer = Stopwatch.StartNew();
            healthy = candidate != null && UpdateTrial.Healthy(plan.Connected, () => candidate.HasExited,
                timeout => UpdateTrial.Probe(installer, plan, candidate.Id, timeout),
                () => timer.Elapsed, Thread.Sleep);
        }
        catch (Exception ex)
        {
            Log($"Trial startup failed ({ex.GetType().Name}).");
        }
        using (stop)
        using (candidate)
        {
            if (healthy && candidate is { HasExited: false } && UpdateState.Matches(installer.Root, plan, false))
            {
                installer.Commit();
                TryDelete(zip);
                Log("Update confirmed.");
                if (reply == null) Environment.ExitCode = 0;
                return;
            }

            Log(candidate is null or { HasExited: true } ? "The new version did not stay open. Rolling back."
                : plan.Connected ? "The new version did not bring the connection back. Rolling back."
                : "The new version changed the saved state. Rolling back.");
            try
            {
                // A failed trial may still show a perfectly responsive window. Stop only our child.
                if (candidate is { HasExited: false })
                {
                    stop?.Set();
                    if (!candidate.WaitForExit(5000) && IsInstalledApp(candidate, installer))
                    {
                        candidate.Kill();
                        candidate.WaitForExit(5000);
                    }
                }
                if (candidate is { HasExited: false } || AppIsRunning(installer))
                    throw new IOException("Cannot safely replace an app which is still running.");
                installer.Rollback();
                Log("The previous version and its settings are back.");
            }
            catch (Exception ex)
            {
                Log($"Rollback incomplete ({ex.GetType().Name}). Backup retained.");
            }
        }

        Fail(workDir, version, installer, "start", plan.Connected ? "connection_failed" : "not_started", plan);
    }
}
