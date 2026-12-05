using System.Collections.Concurrent;

namespace ServiceLib;

/// <summary>
/// How ping tests go under "Бережные подключения": a few at once, one at a time per server address, with a quiet pause
/// before the next one to that address. Several handshakes to one address in a moment look like a VPN to the filter,
/// which then freezes that address for minutes. One gate serves one run; every other address goes on meanwhile.
/// </summary>
public sealed class V2pnCalmGate(int atOnce, TimeSpan pause)
{
    private sealed class Door
    {
        public readonly SemaphoreSlim Turn = new(1, 1);

        // When the last test of this address ended (Stopwatch); null before the first.
        public long? Left;
    }

    private readonly SemaphoreSlim _slots = new(atOnce, atOnce);
    private readonly ConcurrentDictionary<string, Door> _doors = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Runs <paramref name="test"/> when its turn comes. A server without an address (a group) only waits for a free
    /// slot. The wait for the address holds no slot, so a long queue to one address does not stop the others.
    /// </summary>
    public async Task<T> RunAsync<T>(string? address, Func<Task<T>> test, CancellationToken ct = default)
    {
        var host = address?.Trim() ?? string.Empty;
        var door = host.Length == 0 ? null : _doors.GetOrAdd(host, _ => new Door());
        if (door != null)
        {
            await door.Turn.WaitAsync(ct).ConfigureAwait(false);
        }
        try
        {
            if (door?.Left is { } left && pause - Stopwatch.GetElapsedTime(left) is var wait && wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, ct).ConfigureAwait(false);
            }
            await _slots.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                return await test().ConfigureAwait(false);
            }
            finally
            {
                if (door != null)
                {
                    door.Left = Stopwatch.GetTimestamp();
                }
                _slots.Release();
            }
        }
        finally
        {
            door?.Turn.Release();
        }
    }
}
