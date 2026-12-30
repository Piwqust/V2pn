namespace ServiceLib;

/// <summary>
/// V2pn: keeps the computer from falling asleep by itself while the always-connected mode holds a connection: a computer
/// that sleeps has no VPN, whatever the servers do (on the owner's PC the plan put it to sleep after 45 minutes, and three
/// nights of a week were spent so). The screen may still turn off. Sleep the person asks for (the Start menu, the lid, the
/// power button) is not prevented: Windows does not ask programs about that.
///
/// Windows: a power request, seen in "powercfg /requests" with its reason, which Windows drops when V2pn ends for any
/// reason. macOS: caffeinate, which ends with V2pn. Elsewhere nothing is done, and the settings do not offer it.
/// </summary>
public static class V2pnKeepAwake
{
    private static readonly Lock Gate = new();
    private static nint _request;
    private static Process? _caffeinate;
    private static bool _on;

    public static bool Supported => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    public static bool Active
    {
        get { lock (Gate) { return _on; } }
    }

    /// <summary>Cheap when nothing changes: it is called at every look at the connection.</summary>
    public static void Set(bool on)
    {
        lock (Gate)
        {
            if (_on == on)
            {
                return;
            }
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    _on = SetWindows(on);
                }
                else if (OperatingSystem.IsMacOS())
                {
                    _on = SetMac(on);
                }
                else
                {
                    return;
                }
                Logging.SaveLog(_on ? "V2pn always on: the computer is kept awake"
                    : on ? "V2pn always on: the computer could not be kept awake" : "V2pn always on: the computer may sleep again");
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(V2pnKeepAwake), ex);
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private static bool SetWindows(bool on)
    {
        if (_request == 0)
        {
            var reason = new ReasonContext { Flags = PowerRequestContextSimpleString, Reason = "V2pn keeps the connection" };
            _request = PowerCreateRequest(ref reason);
            if (_request is 0 or -1)
            {
                _request = 0;
                return false;
            }
        }
        return on ? PowerSetRequest(_request, PowerRequestSystemRequired)
            : !PowerClearRequest(_request, PowerRequestSystemRequired);
    }

    private static bool SetMac(bool on)
    {
        if (!on)
        {
            _caffeinate?.Kill();
            _caffeinate?.Dispose();
            _caffeinate = null;
            return false;
        }
        var start = new ProcessStartInfo("/usr/bin/caffeinate") { UseShellExecute = false };
        start.ArgumentList.Add("-i");
        // Ends with V2pn, however V2pn ends.
        start.ArgumentList.Add("-w");
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        _caffeinate = Process.Start(start);
        return _caffeinate != null;
    }

    private const uint PowerRequestContextSimpleString = 1;
    private const int PowerRequestSystemRequired = 1;

    // REASON_CONTEXT: the string is the first member of a union that is three pointers long on 64-bit Windows.
    [StructLayout(LayoutKind.Sequential)]
    private struct ReasonContext
    {
        public uint Version;
        public uint Flags;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string Reason;

        private readonly nint _reserved1;
        private readonly nint _reserved2;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint PowerCreateRequest(ref ReasonContext context);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PowerSetRequest(nint request, int type);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PowerClearRequest(nint request, int type);
}
