namespace ServiceLib;

/// <summary>
/// How much of a subscription was spent each day, for a provider's tab. Panels send one running total; the days come
/// from its growth between two answers, so they count every device of the subscription, and what was spent while V2pn was
/// closed falls on the day it asked again. Kept on this computer only.
/// </summary>
public sealed class V2pnTabUsage(string? file)
{
    public const int Shown = 14;
    private const int Kept = 40;

    /// <summary>One subscription: the total of the last answer and what each day added to it.</summary>
    public sealed class Log
    {
        public long Last { get; set; }

        /// <summary>"2026-12-19" and bytes.</summary>
        public SortedDictionary<string, long> Days { get; set; } = new(StringComparer.Ordinal);
    }

    private static readonly Lazy<V2pnTabUsage> _instance = new(() => new(Utils.GetConfigPath("v2pnTabUsage.json")));

    public static V2pnTabUsage Instance => _instance.Value;

    private readonly Lock _lock = new();
    private Dictionary<string, Log>? _logs;

    private static string Key(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Adds an answer to a log. The first one only says where to count from.</summary>
    public static Log Note(Log? log, long total, DateOnly today)
    {
        var key = Key(today);
        if (log == null)
        {
            return new Log { Last = total, Days = { [key] = 0 } };
        }
        // A smaller total is a new period: all of it was spent since.
        var spent = total >= log.Last ? total - log.Last : total;
        log.Last = total;
        log.Days[key] = log.Days.GetValueOrDefault(key) + spent;
        while (log.Days.Count > Kept)
        {
            log.Days.Remove(log.Days.Keys.First());
        }
        return log;
    }

    /// <summary>The last <see cref="Shown"/> days with nothing for the days without an answer; empty until there are two days to compare.</summary>
    public static IReadOnlyList<(DateOnly Day, long Bytes)> Days(Log? log, DateOnly today)
    {
        if (log == null || (log.Days.Count < 2 && log.Days.Values.Sum() == 0))
        {
            return [];
        }
        return Enumerable.Range(0, Shown).Select(i => today.AddDays(i - Shown + 1)).Select(d => (d, log.Days.GetValueOrDefault(Key(d)))).ToList();
    }

    /// <summary>Takes what the panel said last about the subscription.</summary>
    public void Note(SubInfoItem? info, DateOnly today)
    {
        if (info is not { HasUserInfo: true } || info.Id.IsNullOrEmpty())
        {
            return;
        }
        lock (_lock)
        {
            var logs = Load();
            var total = info.Upload + info.Download;
            var log = logs.GetValueOrDefault(info.Id);
            if (log != null && log.Last == total && log.Days.ContainsKey(Key(today)))
            {
                return;
            }
            logs[info.Id] = Note(log, total, today);
            Save(logs);
        }
    }

    public IReadOnlyList<(DateOnly Day, long Bytes)> For(string? subId, DateOnly today)
    {
        lock (_lock)
        {
            return subId == null ? [] : Days(Load().GetValueOrDefault(subId), today);
        }
    }

    private Dictionary<string, Log> Load()
    {
        if (_logs != null)
        {
            return _logs;
        }
        try
        {
            if (file != null && File.Exists(file))
            {
                _logs = JsonUtils.Deserialize<Dictionary<string, Log>>(File.ReadAllText(file));
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(V2pnTabUsage), ex);
        }
        return _logs ??= [];
    }

    private void Save(Dictionary<string, Log> logs)
    {
        if (file == null)
        {
            return;
        }
        try
        {
            // Aside and moved over: a computer switched off mid-write keeps the old counts.
            var aside = file + ".tmp";
            File.WriteAllText(aside, JsonUtils.Serialize(logs));
            File.Move(aside, file, overwrite: true);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(V2pnTabUsage), ex);
        }
    }
}
