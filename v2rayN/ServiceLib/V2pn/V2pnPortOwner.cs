namespace ServiceLib;

/// <summary>A program that listens on a local port.</summary>
public sealed record V2pnPortHolder(int Pid, string? FilePath)
{
    /// <summary>What the log says about it: the file name and the process number.</summary>
    public string Describe() =>
        FilePath.IsNotEmpty() ? $"{System.IO.Path.GetFileName(FilePath)} (pid {Pid}, {FilePath})" : $"pid {Pid}";

    /// <summary>The program is a file inside <paramref name="folder"/>: for V2pn's bin folder, one of its own cores.</summary>
    public bool IsFrom(string? folder)
    {
        if (string.IsNullOrWhiteSpace(FilePath) || string.IsNullOrWhiteSpace(folder))
        {
            return false;
        }
        var root = folder.Replace('\\', '/').TrimEnd('/') + "/";
        var path = FilePath.Replace('\\', '/');
        return root.Length > 1 && path.Length > root.Length
            && path.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
            && !path[root.Length..].Split('/').Any(s => s is "." or ".." or "");
    }
}

/// <summary>
/// Who holds a local port. "Port 10808 is held by another program" was all V2pn could say, and it said it also of its
/// own previous core that had not finished exiting (2026-12-09, 2026-12-10): the log named no one, so the two could
/// not be told apart, and V2pn switched itself off over a program that was its own. Asking Windows for the listener
/// table gives the process number; with it V2pn can wait for, or stop, its own core and name any other program.
/// </summary>
public static class V2pnPortOwner
{
    /// <summary>The program that listens on <paramref name="port"/> of this computer, when Windows says who it is.</summary>
    public static V2pnPortHolder? Find(int port)
    {
        if (!OperatingSystem.IsWindows() || port is <= 0 or > ushort.MaxValue)
        {
            return null;
        }
        try
        {
            foreach (var family in new[] { AfInet, AfInet6 })
            {
                if (ReadListeners(family) is { } table && FindPid(table, family == AfInet6, port) is { } pid)
                {
                    return new V2pnPortHolder(pid, ImagePath(pid));
                }
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(V2pnPortOwner), ex);
        }
        return null;
    }

    // The restricted relay only connects to 127.0.0.1. A listener on ::1, 127.0.0.2 or
    // every interface is not proof of ownership of this particular loopback socket.
    internal static int? FindLoopbackPid(int port)
    {
        if (!OperatingSystem.IsWindows() || port is <= 0 or > ushort.MaxValue) return null;
        try
        {
            return ReadListeners(AfInet) is { } table ? FindPid(table, false, port, exactLoopback: true) : null;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(FindLoopbackPid), ex);
            return null;
        }
    }

    /// <summary>Only a core this instance launched. Verify PID, creation time, executable and current listener
    /// while holding a process handle, so a new owner or a reused PID is never terminated.</summary>
    internal static bool TryStopOwn(int pid, int port, string folder, DateTime? launched, int waitMs = 3000)
    {
        if (!OperatingSystem.IsWindows() || launched == null)
        {
            return false;
        }
        try
        {
            using var process = Process.GetProcessById(pid);
            _ = process.Handle;
            if (process.StartTime.ToUniversalTime() != launched ||
                Find(port) is not { } holder || holder.Pid != pid || !holder.IsFrom(folder)
                || !string.Equals(holder.FilePath, ImagePath(pid), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            process.Kill();
            return process.WaitForExit(waitMs);
        }
        catch (ArgumentException)
        {
            return true; // gone already
        }
        catch (Exception ex)
        {
            Logging.SaveLog($"V2pn: pid {pid} could not be stopped: {ex.Message}");
            return false;
        }
    }

    private const int AfInet = 2;
    private const int AfInet6 = 23;
    private const int TcpTableOwnerPidListener = 3;
    private const int ErrorInsufficientBuffer = 122;

    private const int Row4 = 24; // state, local address, local port, remote address, remote port, pid
    private const int Row6 = 56; // local address (16), scope, local port, remote address (16), scope, remote port, state, pid

    /// <summary>
    /// The process that listens on <paramref name="port"/> in a table from GetExtendedTcpTable (listeners with their
    /// owners). Only a listener that takes connections from this computer counts: on every address or on loopback.
    /// </summary>
    internal static int? FindPid(byte[] table, bool v6, int port, bool exactLoopback = false)
    {
        if (table.Length < 4)
        {
            return null;
        }
        var rowSize = v6 ? Row6 : Row4;
        var count = BitConverter.ToInt32(table, 0);
        if (exactLoopback && (v6 || count > (table.Length - 4) / rowSize)) return null;
        int? owner = null;
        for (var i = 0; i < count; i++)
        {
            var at = 4 + i * rowSize;
            if (at + rowSize > table.Length)
            {
                break;
            }
            var localPort = v6 ? BitConverter.ToUInt32(table, at + 20) : BitConverter.ToUInt32(table, at + 8);
            if (NetworkPort(localPort) != port)
            {
                continue;
            }
            var address = v6
                ? new IPAddress(table.AsSpan(at, 16))
                : new IPAddress(table.AsSpan(at + 4, 4));
            if (!address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any)
                && !IPAddress.IsLoopback(address))
            {
                continue;
            }
            var pid = (int)BitConverter.ToUInt32(table, at + (v6 ? 52 : 20));
            if (!exactLoopback) return pid;
            if (address.Equals(IPAddress.Any)) return null;
            if (!address.Equals(IPAddress.Loopback)) continue;
            if (owner.HasValue && owner != pid) return null;
            owner = pid;
        }
        return owner;
    }

    // The port sits in the low 16 bits of a 32-bit field, in network byte order.
    internal static int NetworkPort(uint field) => (int)(((field & 0xFF) << 8) | ((field >> 8) & 0xFF));

    [SupportedOSPlatform("windows")]
    private static byte[]? ReadListeners(int family)
    {
        var size = 0;
        var result = GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, TcpTableOwnerPidListener, 0);
        // The table can grow between the two calls.
        for (var attempt = 0; attempt < 4 && result is ErrorInsufficientBuffer or 0; attempt++)
        {
            size += 512;
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                result = GetExtendedTcpTable(buffer, ref size, false, family, TcpTableOwnerPidListener, 0);
                if (result == 0)
                {
                    var bytes = new byte[size];
                    Marshal.Copy(buffer, bytes, 0, size);
                    return bytes;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        return null;
    }

    [SupportedOSPlatform("windows")]
    private static string? ImagePath(int pid)
    {
        // The limited right is enough to read the file name of a process of another user or an elevated one.
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero)
        {
            return null;
        }
        try
        {
            var buffer = new StringBuilder(1024);
            var length = buffer.Capacity;
            return QueryFullProcessImageName(handle, 0, buffer, ref length) ? buffer.ToString(0, length) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private const uint ProcessQueryLimitedInformation = 0x1000;

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool sort,
        int family, int tableClass, uint reserved);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "QueryFullProcessImageNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int size);
}
