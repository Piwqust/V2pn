namespace ServiceLib;

// Device-local counters. Only codes, timestamps and opaque keys. No URLs, program names or IP addresses.
public sealed record V2pnEvent(long At, string Code, long Value, string Key = "");
public sealed record V2pnQuality(int Total, int Good, int Median, int P95, int[] Samples)
{
    public double Reliability => (Good + 2.0) / (Total + 3);
    public double WorkScore => Reliability * 1000 - Math.Min(P95, 2500) * .15;
    public static V2pnQuality From(IEnumerable<int> delays)
    {
        var all = delays.ToArray();
        var ok = all.Where(x => x > 0).Order().ToArray();
        var middle = ok.Length / 2;
        var median = ok.Length == 0 ? 0 : (int)(((long)ok[middle] + ok[(ok.Length - 1) / 2] + 1) / 2);
        return new(all.Length, ok.Length, median,
            ok.Length == 0 ? 0 : ok[(int)Math.Ceiling(.95 * ok.Length) - 1], all.TakeLast(14).ToArray());
    }
}

public sealed record V2pnDay(DateTime Date, V2pnEvent[] Items)
{
    public int Passed => Items.Count(e => e.Code == "ok");
    public int Missed => Items.Count(e => e.Code == "miss");
    public int Switches => Items.Count(e => e.Code == "auto-switch");
    public long Traffic => Items.Where(e => e.Code == "traffic").Sum(e => e.Value);
    public long? LastRecovery => Items.LastOrDefault(e => e.Code == "recovered")?.Value;

    public static V2pnDay[] Week(IEnumerable<V2pnEvent> items, DateTime today)
    {
        // Use local calendar boundaries, including 23 and 25 hour days.
        var groups = items.ToLookup(e => DateTimeOffset.FromUnixTimeSeconds(e.At).LocalDateTime.Date);
        return Enumerable.Range(0, 7).Select(i => today.Date.AddDays(i - 6))
            .Select(day => new V2pnDay(day, groups[day].ToArray())).ToArray();
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(V2pnEvent[]))]
internal partial class V2pnHistoryJson : System.Text.Json.Serialization.JsonSerializerContext;

public static class V2pnHistory
{
    private static readonly object Gate = new();
    private static readonly List<V2pnEvent> Events = [];
    private static readonly List<V2pnEvent> Samples = [];
    private static readonly SemaphoreSlim Writes = new(1,1);
    private static System.Threading.Timer? _timer;
    private static string? _file;
    private static long _started, _outage;
    private static bool _attempted;
    private static bool _dirty;
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private static int _trafficIndex = -1;
    private const long MaxTraffic = 1L << 42; // kB per bucket, leaves ample headroom for sums
    internal static bool Valid(V2pnEvent? e, long now)
    {
        if (e == null || e.At < now - 604800 || e.At > now) return false;
        if (e.Code is "sample" or "speed")
            return e.Key is { Length: 24 } && e.Key.All(char.IsAsciiHexDigit) &&
                e.Value is >= int.MinValue and <= int.MaxValue && (e.Code == "sample" || e.Value > 0);
        if (e.Key != "" || e.Value < 0) return false;
        if (e.Code == "traffic") return e.Value <= MaxTraffic;
        return e.Value <= int.MaxValue && e.Code is "ok" or "miss" or "ready" or "recovered" or
            "network" or "restart" or "start" or "off" or "failed" or "auto-switch" or "port-own" or
            "fallback" or "rejected" or "unchanged" or "guard" or "resume" or "lease" or "deferred";
    }
    private static int _generation;
    public static DateTimeOffset? ConnectedSince { get; private set; }
    public static bool Enabled { get; private set; }
    public static string Key(string id, string network) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(network + "\n" + id)))[..24];
    public static void Start()
    {
        lock (Gate)
        {
            if (_file != null) return;
            _file = Utils.GetConfigPath("v2pn-week.json");
            Enabled = !File.Exists(_file + ".off");
            if (Enabled && new FileInfo(_file) is { Exists: true, Length: < 8_000_000 })
            {
                try
                {
                    var items = JsonSerializer.Deserialize(File.ReadAllText(_file), V2pnHistoryJson.Default.V2pnEventArray) ?? [];
                    var now = Now;
                    foreach (var e in items.Where(e => Valid(e, now)).OrderBy(e => e.At))
                        (e.Code is "sample" or "speed" ? Samples : Events).Add(e);
                    Trim();
                    _dirty = Samples.Count + Events.Count != items.Length;
                }
                catch (Exception ex) { Logging.SaveLog(nameof(V2pnHistory), ex); }
            }
            _timer = new(_ => Flush(), null, Enabled ? 15000 : Timeout.Infinite, 30000);
        }
    }

    private static void Trim()
    {
        var before = Samples.Count + Events.Count;
        var cutoff = Now - 604800;
        foreach (var (list,limit) in new[] { (Events, 24000), (Samples, 32000) })
        {
            if (list.Count > limit) list.RemoveRange(0, list.Count-limit);
            list.RemoveAll(e => e.At < cutoff);
        }
        if (before != Samples.Count + Events.Count)
        {
            _dirty = true;
            _trafficIndex = -1;
        }
    }

    public static void Flush()
    {
        if (!Writes.Wait(0)) return;
        try
        {
            V2pnEvent[] snapshot;
            int generation;
            lock (Gate)
            {
                if (!Enabled || _file == null) return;
                // Expired history should leave the disk even after the last connection stops.
                var cutoff = Now - 604800;
                if (!_dirty && (Events.Count == 0 || Events[0].At >= cutoff) &&
                    (Samples.Count == 0 || Samples[0].At >= cutoff)) return;
                Trim();
                generation = _generation;
                snapshot = [..Events, ..Samples];
                _dirty = false;
            }
            using (var stream = File.Create(_file + ".tmp"))
                JsonSerializer.Serialize(stream, snapshot, V2pnHistoryJson.Default.V2pnEventArray);
            lock (Gate)
            {
                if (Enabled && generation == _generation) File.Move(_file + ".tmp", _file, true);
                else File.Delete(_file + ".tmp");
            }
        }
        catch (Exception ex) { lock (Gate) _dirty = true; Logging.SaveLog(nameof(V2pnHistory), ex); }
        finally { Writes.Release(); }
    }

    public static void Reset(bool enabled)
    {
        Writes.Wait();
        try
        {
            lock (Gate)
            {
                if (_file == null) return;
                if (enabled) File.Delete(_file + ".off");
                else File.WriteAllText(_file + ".off", "");
                Enabled = enabled;
                _timer?.Change(enabled ? 15000 : Timeout.Infinite, 30000);
                _generation++;
                _dirty = false;
                _trafficIndex = -1;
                _started = _outage = 0;
                Events.Clear(); Samples.Clear();
                File.Delete(_file);
                File.Delete(_file + ".tmp");
            }
        }
        finally { Writes.Release(); }
    }

    public static V2pnEvent[] Read()
    {
        lock (Gate) { Trim(); return Events.ToArray(); }
    }

    public static void Note(string code, int value = 0)
    {
        lock (Gate)
        {
            if (code == "off" && !_attempted) return;
            if (code == "start") { _attempted = true; _started = Stopwatch.GetTimestamp(); ConnectedSince = null; }
            if (code is "off" or "failed") _attempted = false;
            if (code is "off" or "failed") { _started = _outage = 0; ConnectedSince = null; }
            if (!Enabled) return;
            var e = new V2pnEvent(Now, code, value);
            if (!Valid(e, e.At)) return;
            Events.Add(e);
            _dirty = true;
        }
    }

    public static void Check(string id, bool ok, int ms)
    {
        lock (Gate)
        {
            if (ok)
            {
                ConnectedSince ??= DateTimeOffset.Now;
                if (_started != 0) Note("ready", (int)Stopwatch.GetElapsedTime(_started).TotalMilliseconds);
                if (_outage != 0) Note("recovered", (int)Stopwatch.GetElapsedTime(_outage).TotalMilliseconds);
                _started = _outage = 0;
            }
            else if (_outage == 0) _outage = Stopwatch.GetTimestamp();
            Note(ok ? "ok" : "miss", ok ? ms : 0);
            Sample(id, ok ? Math.Max(1, ms) : -1);
        }
    }

    public static void Sample(string id, int value, bool speed = false)
    {
        if (!Enabled || string.IsNullOrEmpty(id) || value == 0) return;
        lock (Gate)
        {
            if (!Enabled) return;
            Samples.Add(new(Now, speed ? "speed" : "sample", value, Key(id,V2pnNetworkId.Current)));
            if (Samples.Count > 33000) Trim();
            _dirty = true;
        }
    }

    public static Dictionary<string, (V2pnQuality Quality, long Speed)> Scores()
    {
        V2pnEvent[] samples;
        lock (Gate) { Trim(); samples = Samples.ToArray(); }
        return samples.GroupBy(x => x.Key).ToDictionary(g => g.Key, g =>
            (V2pnQuality.From(g.Where(e => e.Code == "sample").Select(e => (int)e.Value)),
            g.LastOrDefault(e => e.Code == "speed")?.Value ?? 0L));
    }

    // The statistics callback reports deltas in kB (KiB on Xray). Aggregate into five-minute buckets.
    public static void Traffic(long kb)
    {
        if (!Enabled || kb <= 0) return;
        lock (Gate)
        {
            if (!Enabled || kb > MaxTraffic) return;
            var now = Now;
            var bucket = now / 300;
            if (_trafficIndex < 0)
                _trafficIndex = Events.FindLastIndex(e => e.Code == "traffic" && e.At / 300 == bucket);
            if (_trafficIndex >= 0 && Events[_trafficIndex].At / 300 == bucket)
            {
                var point = Events[_trafficIndex];
                Events[_trafficIndex] = point with { Value = Math.Min(MaxTraffic, point.Value + kb) };
            }
            else
            {
                _trafficIndex = Events.Count;
                Events.Add(new(now, "traffic", kb));
            }
            _dirty = true;
        }
    }
}
