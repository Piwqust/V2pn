namespace ServiceLib;

/// <summary>
/// V2pn started by the sign-in task used to run at "below normal": the task's XML named no priority, and Task Scheduler then
/// takes 7, its class for background jobs. The cores V2pn starts inherit the class of the process that starts them, so
/// xray ran at "below normal" too. Under a busy processor (a build, a browser, a game) such a core answers late, the
/// connection check times out and V2pn takes a working server for a dead one. A VPN that carries the whole PC's traffic
/// belongs to the foreground: it runs at "normal".
/// <para>
/// Priority 7 lowers more than the processor: the process also gets the low disk priority (1 of 0-4, normal is 2) and
/// memory priority 2 (of 1-5, normal is 5), and the cores inherit both. On the owner's PC (2026-12-11) V2pn.exe and its
/// xray still ran so after 1.7.1 had raised the processor class: every read from the disk waited behind other programs',
/// at the start after sign-in most of all, and Windows took their memory pages back first. Both are raised to normal
/// here too.
/// </para>
/// </summary>
public static class V2pnProcessPriority
{
    /// <summary>
    /// The class to raise a process to, or null when it needs none. Only a class below normal is raised: one the person
    /// or a tool set higher on purpose stays as it is.
    /// </summary>
    public static ProcessPriorityClass? RaiseTo(ProcessPriorityClass current) =>
        current is ProcessPriorityClass.BelowNormal or ProcessPriorityClass.Idle ? ProcessPriorityClass.Normal : null;

    /// <summary>IO_PRIORITY_HINT: very low 0, low 1, normal 2, high 3, critical 4. Only below normal is raised.</summary>
    public static int? RaiseDiskTo(int current) => current is >= 0 and < IoPriorityNormal ? IoPriorityNormal : null;

    /// <summary>Memory priority 1 (very low) to 5 (normal). Only below normal is raised.</summary>
    public static int? RaiseMemoryTo(int current) => current is >= 1 and < MemoryPriorityNormal ? MemoryPriorityNormal : null;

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
            if (RaiseTo(before) is { } target)
            {
                me.PriorityClass = target;
                Logging.SaveLog($"V2pn: the priority was {before}, now {target}");
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(V2pnProcessPriority), ex);
        }
        RaiseDiskAndMemory();
    }

    [SupportedOSPlatform("windows")]
    private static void RaiseDiskAndMemory()
    {
        var me = GetCurrentProcess();
        try
        {
            var disk = 0;
            if (NtQueryInformationProcess(me, ProcessIoPriority, ref disk, sizeof(int), IntPtr.Zero) == 0
                && RaiseDiskTo(disk) is { } diskTarget)
            {
                var status = NtSetInformationProcess(me, ProcessIoPriority, ref diskTarget, sizeof(int));
                Logging.SaveLog(status == 0
                    ? $"V2pn: the disk priority was {disk}, now {diskTarget} (normal)"
                    : $"V2pn: the disk priority is {disk} (below normal) and could not be raised (0x{status:X8})");
            }

            var memory = 0;
            if (GetProcessInformation(me, ProcessMemoryPriority, ref memory, sizeof(int))
                && RaiseMemoryTo(memory) is { } memoryTarget)
            {
                Logging.SaveLog(SetProcessInformation(me, ProcessMemoryPriority, ref memoryTarget, sizeof(int))
                    ? $"V2pn: the memory priority was {memory}, now {memoryTarget} (normal)"
                    : $"V2pn: the memory priority is {memory} (below normal) and could not be raised ({Marshal.GetLastWin32Error()})");
            }
        }
        catch (Exception ex)
        {
            // Both calls are there since Windows 8; on anything older the process keeps what it was given.
            Logging.SaveLog(nameof(V2pnProcessPriority), ex);
        }
    }

    private const int IoPriorityNormal = 2;
    private const int MemoryPriorityNormal = 5;
    // PROCESSINFOCLASS ProcessIoPriority; PROCESS_INFORMATION_CLASS ProcessMemoryPriority.
    private const int ProcessIoPriority = 33;
    private const int ProcessMemoryPriority = 0;

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr process, int infoClass, ref int info, int length, IntPtr returnLength);

    [DllImport("ntdll.dll")]
    private static extern int NtSetInformationProcess(IntPtr process, int infoClass, ref int info, int length);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessInformation(IntPtr process, int infoClass, ref int info, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref int info, int size);
}
