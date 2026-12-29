using ServiceLib;

namespace AmazTool;

/// <summary>Commit an upgrade only after the new instance has actually restored service.</summary>
internal static class UpdateTrial
{
    internal static bool Healthy(bool connected, Func<bool> exited, Func<TimeSpan, bool> probe,
        Func<TimeSpan> elapsed, Action<TimeSpan> sleep)
    {
        // Long enough for a slow computer and for the tunnel's adapter; the way back starts only after it.
        var deadline = TimeSpan.FromSeconds(connected ? 35 : 12);
        var consecutive = 0;
        while (elapsed() < deadline)
        {
            if (exited()) return false;
            if (connected)
            {
                var left = deadline - elapsed();
                if (left <= TimeSpan.Zero) return false;
                var ok = probe(left < TimeSpan.FromSeconds(3) ? left : TimeSpan.FromSeconds(3));
                consecutive = ok ? consecutive + 1 : 0;
                if (consecutive >= 2 && elapsed() >= TimeSpan.FromSeconds(6) && elapsed() <= deadline)
                    return !exited();
            }
            sleep(TimeSpan.FromMilliseconds(850));
        }
        return !connected && !exited();
    }

    internal static bool Probe(Installer installer, V2pnUpdatePlan plan, int pid, TimeSpan timeout) =>
        UpdateState.Matches(installer.Root, plan, checkGenerated: false) &&
        UpdateHealth.Probe(pid, installer.Root, plan.Port, plan.Wildcard, plan.SystemProxy, plan.CheckUrl, timeout);

    // Console.In is synchronized. Calling its ReadLineAsync can block before a timeout is applied.
    internal static string? ReadReply(TextReader input, TimeSpan timeout) =>
        Task.Run(input.ReadLine).WaitAsync(timeout).GetAwaiter().GetResult();

    internal static void Prepare(Installer installer, V2pnUpdatePlan plan, TextReader input,
        TextWriter reply, Func<bool> stillRunning, Func<bool> baseline)
    {
        if (!stillRunning() || !UpdateState.Matches(installer.Root, plan, checkGenerated: true))
            throw new InvalidDataException("The saved profile does not match the running app.");
        if (plan.Core == V2pnUpdatePlan.CheckedCore)
        {
            UpdateProfile.Validate(installer.Root, installer.StagedRoot, Path.Combine(installer.Work, "profile"),
                plan.Core, plan.ConfigHash);
        }
        if (!stillRunning() || (plan.Connected && !baseline()))
            throw new InvalidOperationException("The existing connection could not be verified.");

        reply.WriteLine(V2pnUpdatePlan.Ready);
        reply.Flush();
        if (ReadReply(input, TimeSpan.FromSeconds(10)) != V2pnUpdatePlan.Proceed
            || !stillRunning() || !UpdateState.Matches(installer.Root, plan, checkGenerated: true))
            throw new InvalidOperationException("The profile changed or the app cancelled.");
        reply.WriteLine(V2pnUpdatePlan.Armed);
        reply.Flush();
    }
}
