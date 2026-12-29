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
        return new(all.Length, ok.Length, ok.Length == 0 ? 0 : ok[ok.Length / 2],
            ok.Length == 0 ? 0 : ok[(int)Math.Ceiling(.95 * ok.Length) - 1], all.TakeLast(14).ToArray());
    }
}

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
    private static long _traffic, _trafficMinute;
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
                    var items = JsonSerializer.Deserialize<List<V2pnEvent>>(File.ReadAllText(_file)) ?? [];
                    foreach (var e in items.Where(e => e?.At >= Now - 7*86400 && e.At <= Now && e.Code?.Length <= 32 && e.Key?.Length <= 24))
                        (e.Code is "sample" or "speed" ? Samples : Events).Add(e);
                    Trim();
                }
                catch (Exception ex) { Logging.SaveLog(nameof(V2pnHistory), ex); }
            }
            _timer = new(_ => Flush(), null, 15000, 30000);
        }
    }

    private static void Trim()
    {
        foreach (var (list,limit) in new[] { (Events, 10000), (Samples, 32000) })
        {
            if (list.Count > limit) list.RemoveRange(0, list.Count-limit);
            if (list.Count != 0 && list[0].At < Now - 604800) list.RemoveAll(e => e.At < Now - 604800);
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
                if (!_dirty || !Enabled || _file == null) return;
                Trim();
                generation = _generation;
                snapshot = [..Events, ..Samples];
                _dirty = false;
            }
            File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(snapshot));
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
        lock (Gate)
        {
            if (_file == null) return;
            if (enabled) File.Delete(_file + ".off");
            else File.WriteAllText(_file + ".off", "");
            Enabled = enabled;
            _generation++;
            _started = _outage = _traffic = 0;
            Events.Clear(); Samples.Clear();
            File.Delete(_file);
            File.Delete(_file + ".tmp");
        }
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
            Events.Add(new(Now, code, value)); _dirty = true;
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
        lock (Gate)
        {
            Trim();
            return Samples.GroupBy(x => x.Key).ToDictionary(g => g.Key, g =>
                (V2pnQuality.From(g.Where(e => e.Code == "sample").Select(e => (int)e.Value)),
                g.LastOrDefault(e => e.Code == "speed")?.Value ?? 0L));
        }
    }

    // The statistics callback reports deltas in kB (KiB on Xray). Aggregate into minute buckets.
    public static void Traffic(long kb)
    {
        if (!Enabled || kb <= 0) return;
        lock (Gate)
        {
            var minute = Now / 60;
            if (_trafficMinute != minute)
            {
                _trafficMinute = minute;
                _traffic = 0;
            }
            _traffic += kb;
            var index = Events.FindLastIndex(e => e.Code == "traffic" && e.At / 60 == minute);
            var point = new V2pnEvent(Now, "traffic", _traffic);
            if (index >= 0) Events[index] = point with { Value = Events[index].Value + kb };
            else Events.Add(point);
            _dirty = true;
        }
    }
}
