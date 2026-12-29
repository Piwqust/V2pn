namespace ServiceLib;

// In-memory on purpose. On a new app launch, a postponed config can safely be used.
// A short agent lease can only extend protection, never shorten a manual hold.
public static class V2pnWorkGuard
{
    internal static V2pnWorkGuardState Shared { get; } = new(() => DateTimeOffset.UtcNow, V2pnHistory.Note);
    public static DateTimeOffset Until => Shared.Until;
    public static bool Active => Shared.Active;
    public static void Set(DateTimeOffset until) => Shared.Set(until);
    public static DateTimeOffset Lease(int minutes) => Shared.Lease(minutes);
    private static readonly object Gate = new();
    private static bool _pending;
    public static bool Pending { get { lock (Gate) return _pending; } }
    public static void MarkPending(bool value = true) { lock (Gate) _pending = value; }
    internal const string WarningRu = "Включено «Не прерывать работу». Завершите этот режим перед изменением подключения.";
    internal const string WarningEn = "Work protection is on. End it before changing the connection.";
    public static string Warning => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? WarningRu : WarningEn;

    public static bool WarnIfActive()
    {
        if (!Active) return false;
        NoticeManager.Instance.SendMessageAndEnqueue(Warning);
        return true;
    }
}

internal sealed class V2pnWorkGuardState(Func<DateTimeOffset> utcNow, Action<string, int>? note = null)
{
    private readonly object _gate = new();
    private DateTimeOffset _until, _lease;
    public DateTimeOffset Until { get { lock (_gate) return _until > _lease ? _until : _lease; } }
    public bool Active => Until > utcNow();
    public void Set(DateTimeOffset until)
    {
        lock (_gate)
        {
            _until = until;
            if (until <= utcNow()) _lease = default;
        }
        note?.Invoke(Active ? "guard" : "resume", 0);
    }
    public DateTimeOffset Lease(int minutes)
    {
        if (minutes is < 1 or > 60) throw new ArgumentOutOfRangeException(nameof(minutes));
        lock (_gate)
        {
            var end = utcNow().AddMinutes(minutes);
            if (end > _lease) _lease = end;
        }
        note?.Invoke("lease", minutes);
        return Until;
    }
}
