namespace ServiceLib;

/// <summary>
/// V2pn: questions to a port of this computer (is a core listening there yet, is the port taken). Windows answers a
/// connection to a closed port on loopback with a refusal and then repeats the SYN for about 2 s before it gives up
/// (measured 2049 ms on the owner's PC), so every check of a free port used to end at its timeout: 200 ms at each start
/// of the core, and no way to see a core come up sooner than in whole pauses. A socket told to make no SYN retries
/// (SIO_TCP_INITIAL_RTO, Windows 8 and later) is refused at once: 0 ms.
/// </summary>
public static class V2pnLoopback
{
    // SIO_TCP_INITIAL_RTO = _WSAIOW(IOC_VENDOR, 17); TCP_INITIAL_RTO_PARAMETERS { USHORT Rtt; UCHAR MaxSynRetransmissions; }
    // with TCP_INITIAL_RTO_UNSPECIFIED_RTT (0xFFFF) and TCP_INITIAL_RTO_NO_SYN_RETRANSMISSIONS (0xFE), from mstcpip.h.
    private const int SioTcpInitialRto = unchecked((int)0x98000011);
    private static readonly byte[] NoSynRetransmissions = [0xFF, 0xFF, 0xFE, 0x00];

    /// <summary>
    /// Makes a connection from <paramref name="socket"/> fail at once when nothing listens, instead of after the SYN
    /// retries. Windows only; elsewhere a closed port on loopback is refused at once anyway. Best effort: a Windows that
    /// does not know the option keeps the slow refusal, which the callers' timeouts already cover.
    /// </summary>
    public static void FailFast(Socket socket)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        try
        {
            socket.IOControl(SioTcpInitialRto, NoSynRetransmissions, null);
        }
        catch (SocketException)
        {
        }
        catch (PlatformNotSupportedException)
        {
        }
    }

    /// <summary>What a connection to 127.0.0.1:<paramref name="port"/> met.</summary>
    public enum Answer
    {
        /// <summary>A listener took the connection.</summary>
        Accepted,

        /// <summary>Nothing listens there.</summary>
        Refused,

        /// <summary>Neither within the time: a listener whose queue is full (it stopped accepting), or a very busy computer.</summary>
        NoAnswer,
    }

    /// <summary>Connects to 127.0.0.1:<paramref name="port"/> once, with the fast refusal of <see cref="FailFast"/>.</summary>
    public static async Task<Answer> KnockAsync(int port, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        FailFast(socket);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);
        try
        {
            await socket.ConnectAsync(new IPEndPoint(IPAddress.Loopback, port), cts.Token).ConfigureAwait(false);
            return Answer.Accepted;
        }
        catch (OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Answer.NoAnswer;
        }
        catch (SocketException)
        {
            return Answer.Refused;
        }
    }

    /// <summary>
    /// Waits until 127.0.0.1:<paramref name="port"/> takes connections, at most <paramref name="limit"/>; stops early
    /// when <paramref name="gaveUp"/> says so (the process that was to listen has exited). True when it listens.
    /// </summary>
    public static async Task<bool> WaitListeningAsync(int port, TimeSpan limit, Func<bool> gaveUp, TimeSpan? step = null,
        CancellationToken cancellationToken = default)
    {
        if (port is <= 0 or > IPEndPoint.MaxPort)
        {
            return false;
        }
        var pause = step ?? TimeSpan.FromMilliseconds(25);
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var left = limit - watch.Elapsed;
            if (left <= TimeSpan.Zero || gaveUp())
            {
                return false;
            }
            var answer = await KnockAsync(port, left < TimeSpan.FromMilliseconds(200) ? left : TimeSpan.FromMilliseconds(200), cancellationToken)
                .ConfigureAwait(false);
            if (answer == Answer.Accepted)
            {
                return true;
            }
            if (watch.Elapsed + pause >= limit)
            {
                return false;
            }
            await Task.Delay(pause, cancellationToken).ConfigureAwait(false);
        }
    }
}
