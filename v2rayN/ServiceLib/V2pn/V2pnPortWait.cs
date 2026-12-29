namespace ServiceLib;

/// <summary>How the wait for a local port ended.</summary>
/// <param name="Free">Nothing answers on the port.</param>
/// <param name="Holder">Who held it when the wait ran out of patience, when Windows said.</param>
/// <param name="StoppedOwnCore">V2pn stopped a core of its own folder that was holding the port.</param>
public sealed record V2pnPortWaitResult(bool Free, V2pnPortHolder? Holder, bool StoppedOwnCore);

/// <summary>
/// V2pn: waits until the local port is free after the old core was stopped. A slow exit gets its time; if the port is
/// still held then, the holder is asked for: a core from V2pn's own folder holds it for nobody and is stopped, any other
/// program is left alone and named. Only a process whose file is inside V2pn's folder is ever stopped here: the port can
/// be held by the original v2rayN, which uses the same 10808, and that is the person's own program.
/// </summary>
public static class V2pnPortWait
{
    public static async Task<V2pnPortWaitResult> WaitFreeAsync(
        int port,
        string? ownFolder,
        Func<int, bool> busy,
        Func<int, V2pnPortHolder?> find,
        Func<int, bool> kill,
        Func<TimeSpan, Task> delay,
        Action<string>? log = null,
        int tries = 12,
        TimeSpan? step = null)
    {
        var pause = step ?? TimeSpan.FromMilliseconds(250);

        async Task<bool> StillBusyAsync()
        {
            var held = busy(port);
            for (var i = 0; held && i < tries; i++)
            {
                await delay(pause);
                held = busy(port);
            }
            return held;
        }

        if (!await StillBusyAsync())
        {
            return new(true, null, false);
        }

        var holder = find(port);
        if (holder?.IsFrom(ownFolder) == true)
        {
            log?.Invoke($"V2pn: local port {port} is still held by V2pn's own core {holder.Describe()}; checking the process");
            // A stop timeout isn't proof the listener is still there. Always probe again and refresh
            // ownership: the old core may exit late or a different client may take the port.
            var stopped = kill(holder.Pid);
            if (!await StillBusyAsync())
            {
                return new(true, holder, stopped);
            }
            holder = find(port);
        }
        return new(false, holder, false);
    }
}
