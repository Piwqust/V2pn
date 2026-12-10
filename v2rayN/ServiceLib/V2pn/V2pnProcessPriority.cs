namespace ServiceLib;

/// <summary>
/// V2pn started by the sign-in task used to run at "below normal": the task's XML named no priority, and Task Scheduler then
/// takes 7, its class for background jobs. The cores V2pn starts inherit the class of the process that starts them, so
/// xray ran at "below normal" too. Under a busy processor (a build, a browser, a game) such a core answers late, the
/// connection check times out and V2pn takes a working server for a dead one. A VPN that carries the whole PC's traffic
/// belongs to the foreground: it runs at "normal".
/// </summary>
public static class V2pnProcessPriority
{
    /// <summary>
    /// The class to raise a process to, or null when it needs none. Only a class below normal is raised: one the person
    /// or a tool set higher on purpose stays as it is.
    /// </summary>
    public static ProcessPriorityClass? RaiseTo(ProcessPriorityClass current) =>
        current is ProcessPriorityClass.BelowNormal or ProcessPriorityClass.Idle ? ProcessPriorityClass.Normal : null;

    /// <summary>Raises this process to normal when it started below it; call before any core is started.</summary>
    public static void EnsureNormal()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        try
        {
            using var me = Process.GetCurrentProcess();
            var before = me.PriorityClass;
            if (RaiseTo(before) is not { } target)
            {
                return;
            }
            me.PriorityClass = target;
            Logging.SaveLog($"V2pn: the priority was {before}, now {target}");
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(V2pnProcessPriority), ex);
        }
    }
}
