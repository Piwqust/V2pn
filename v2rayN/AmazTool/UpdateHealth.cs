using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace AmazTool;

/// <summary>Checks an installed Windows client without depending on its UI or optional control channel.</summary>
internal static class UpdateHealth
{
    internal sealed record Snapshot(string AppPath, long AppStart, int CorePid, string CorePath,
        long CoreStart, int ParentPid, bool Wildcard, bool ProxyMatches);

    internal static bool Probe(int appPid, string installRoot, int port, bool lan, bool systemProxy,
        string probeUrl, TimeSpan timeout) =>
        OperatingSystem.IsWindows() && Probe(appPid, installRoot, port, lan, systemProxy, probeUrl, timeout,
            () => OperatingSystem.IsWindows() ? Observe(appPid, port, systemProxy) : null);

    internal static bool Probe(int appPid, string installRoot, int port, bool lan, bool systemProxy,
        string probeUrl, TimeSpan timeout, Func<Snapshot?> observe)
    {
        try
        {
            if (appPid <= 0 || port is < 1 or > 65535 || timeout <= TimeSpan.Zero
                || !Path.IsPathFullyQualified(installRoot)
                || !Uri.TryCreate(probeUrl, UriKind.Absolute, out var url)
                || url.Scheme is not ("http" or "https") || url.UserInfo.Length != 0)
                return false;

            using var deadline = new CancellationTokenSource(timeout);
            var before = observe();
            var root = Path.GetFullPath(installRoot);
            if (before == null || before.CorePid <= 0 || before.CorePid == appPid || before.ParentPid != appPid
                || before.AppStart <= 0 || before.CoreStart < before.AppStart
                || !string.Equals(before.AppPath, Path.Combine(root, "V2pn.exe"), StringComparison.OrdinalIgnoreCase)
                || !Path.IsPathFullyQualified(before.CorePath)
                || !Path.GetFullPath(before.CorePath).StartsWith(Path.Combine(root, "bin") + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase)
                || lan != before.Wildcard || (systemProxy && !before.ProxyMatches))
                return false;

            // Check the process identities again. A port can change hands during a successful request.
            return RequestAsync(port, url, deadline.Token).GetAwaiter().GetResult()
                && before == observe() && !deadline.IsCancellationRequested;
        }
        catch
        {
            // Neither the URL nor exception text (which may contain the URL) belongs in update logs.
            return false;
        }
    }

    private static async Task<bool> RequestAsync(int port, Uri url, CancellationToken token)
    {
        using var client = new HttpClient(new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
            UseProxy = true,
            Proxy = new WebProxy($"http://127.0.0.1:{port}", false),
            // Even a bypassed proxy must never turn this into a direct connectivity check.
            ConnectCallback = async (context, cancellation) =>
            {
                if (context.DnsEndPoint.Host != "127.0.0.1" || context.DnsEndPoint.Port != port)
                    throw new HttpRequestException();
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(IPAddress.Loopback, port, cancellation).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        });
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        return ValidResponse(url, response.StatusCode);
    }

    // Same success criteria as ServiceLib.ConnectionHandler.ProbeHttpAsync, including captive portals.
    internal static bool ValidResponse(Uri url, HttpStatusCode status)
    {
        var expects204 = url.Scheme == "https" && url.IsDefaultPort && url.PathAndQuery == "/generate_204"
            && url.Host is "www.google.com" or "www.youtube.com" or "www.googlevideo.com" or "www.gstatic.com";
        return expects204 ? status == HttpStatusCode.NoContent : (int)status is >= 200 and < 300;
    }

    [SupportedOSPlatform("windows")]
    internal static int XrayOwner(int appPid, string root, int port)
    {
        var state = Observe(appPid, port, false);
        return state != null && state.ParentPid == appPid &&
            string.Equals(state.CorePath, Path.Combine(root, "bin", "xray", "xray.exe"), StringComparison.OrdinalIgnoreCase)
            ? state.CorePid : 0;
    }

    [SupportedOSPlatform("windows")]
    private static Snapshot? Observe(int appPid, int port, bool systemProxy)
    {
        var listener = FindListener(ReadTable(2), ReadTable(23), port);
        if (listener == null) return null;
        var (pid, wildcard) = listener.Value;
        using var app = Process.GetProcessById(appPid);
        using var core = Process.GetProcessById(pid);
        if (InstallFlow.ProcessPath(app) is not { } appPath || InstallFlow.ProcessPath(core) is not { } corePath)
            return null;
        var state = new Snapshot(appPath, app.StartTime.ToFileTimeUtc(), pid, corePath, core.StartTime.ToFileTimeUtc(),
            ParentOf(pid), wildcard, !systemProxy || WindowsProxyMatches(port));
        return app.HasExited || core.HasExited ? null : state;
    }

    [SupportedOSPlatform("windows")]
    private static bool WindowsProxyMatches(int port)
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
        return key?.GetValue("ProxyEnable") is 1 && string.IsNullOrWhiteSpace(key.GetValue("AutoConfigURL") as string)
            && ProxyPointsTo(key.GetValue("ProxyServer") as string, port);
    }

    internal static bool ProxyPointsTo(string? server, int port)
    {
        if (string.IsNullOrWhiteSpace(server)) return false;
        var entries = server.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var entry in entries)
        {
            var pair = entry.Split('=', StringSplitOptions.TrimEntries);
            if (pair.Length > 2 || (pair.Length == 1 && entries.Length != 1)
                || (pair.Length == 2 && pair[0].ToLowerInvariant() is not ("http" or "https" or "socks" or "ftp")))
                return false;
            var endpoint = pair[^1];
            if (endpoint != $"127.0.0.1:{port}" && !endpoint.Equals($"localhost:{port}", StringComparison.OrdinalIgnoreCase)
                && endpoint != $"[::1]:{port}")
                return false;
        }
        return entries.Length != 0;
    }

    // MIB_TCPTABLE_OWNER_PID and MIB_TCP6TABLE_OWNER_PID. Go's dual-stack listener often appears
    // only as [::]. A more specific foreign listener on the same port makes ownership ambiguous.
    internal static (int Pid, bool Wildcard)? FindListener(byte[] ipv4, byte[] ipv6, int port)
    {
        var owner = 0;
        var wildcard = false;
        var loopback = false;
        bool Inspect(ReadOnlySpan<byte> table, bool v6)
        {
            var stride = v6 ? 56 : 24;
            if (table.Length < 4) return false;
            var count = BinaryPrimitives.ReadInt32LittleEndian(table);
            if (count < 0 || count > (table.Length - 4) / stride) return false;
            for (var i = 0; i < count; i++)
            {
                var row = table.Slice(4 + i * stride, stride);
                if (BinaryPrimitives.ReadUInt16BigEndian(row[(v6 ? 20 : 8)..]) != port) continue;
                var pid = BinaryPrimitives.ReadInt32LittleEndian(row[^4..]);
                if (pid <= 0 || (owner != 0 && owner != pid)) return false;
                owner = pid;
                var address = v6 ? new IPAddress(row[..16]) : new IPAddress(row.Slice(4, 4));
                wildcard |= address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any);
                loopback |= address.Equals(IPAddress.Loopback);
            }
            return true;
        }

        return Inspect(ipv4, false) && Inspect(ipv6, true) && (wildcard || loopback) ? (owner, wildcard) : null;
    }

    private static byte[] ReadTable(int family)
    {
        const int listenerWithPid = 3;
        const uint insufficientBuffer = 122;
        int size = 0;
        byte[]? bytes = null;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var error = GetExtendedTcpTable(bytes, ref size, false, family, listenerWithPid, 0);
            if (error == 0 && bytes != null) return bytes;
            if (error != insufficientBuffer) break;
            size += 512;
            bytes = new byte[size];
        }
        throw new InvalidOperationException();
    }

    private static int ParentOf(int pid)
    {
        using var processes = CreateToolhelp32Snapshot(2, 0);
        if (processes.IsInvalid) return 0;
        var entry = new ProcessEntry { Size = Marshal.SizeOf<ProcessEntry>() };
        for (var ok = Process32FirstW(processes, ref entry); ok; ok = Process32NextW(processes, ref entry))
            if (entry.Pid == pid) return entry.Parent;
        return 0;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public int Size, Usage, Pid;
        public nint Heap;
        public int Module, Threads, Parent, Priority, Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string Name;
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint GetExtendedTcpTable([Out] byte[]? table, ref int size, bool sort, int family, int type, int reserved);

    [DllImport("kernel32.dll")]
    private static extern SafeFileHandle CreateToolhelp32Snapshot(int flags, int pid);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool Process32FirstW(SafeFileHandle snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool Process32NextW(SafeFileHandle snapshot, ref ProcessEntry entry);
}
