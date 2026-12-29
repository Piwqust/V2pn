namespace ServiceLib;

// In-memory on purpose. On a new app launch, a postponed config can safely be used.
// A short agent lease can only extend protection, never shorten a manual hold.
public static class V2pnWorkGuard
{
    private static readonly object Gate = new();
    private static DateTimeOffset _until, _lease;
    private static bool _pending;
    public static DateTimeOffset Until { get { lock (Gate) return _until > _lease ? _until : _lease; } }
    public static bool Active => Until > DateTimeOffset.UtcNow;
    public static bool Pending { get { lock (Gate) return _pending; } }
    public static void MarkPending(bool value = true) { lock (Gate) _pending = value; }
    public static void Set(DateTimeOffset until)
    {
        lock (Gate)
        {
            _until = until;
            if (until <= DateTimeOffset.UtcNow) _lease = default;
        }
        V2pnHistory.Note(Active ? "guard" : "resume");
    }
    public static DateTimeOffset Lease(int minutes)
    {
        if (minutes is < 1 or > 60) throw new ArgumentOutOfRangeException(nameof(minutes));
        lock (Gate)
        {
            var end = DateTimeOffset.UtcNow.AddMinutes(minutes);
            if (end > _lease) _lease = end;
        }
        V2pnHistory.Note("lease", minutes);
        return Until;
    }
    public static string Warning => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"
        ? "Включено «Не прерывать работу». Завершите этот режим перед изменением подключения."
        : "Work protection is on. End it before changing the connection.";
}
