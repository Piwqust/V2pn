namespace ServiceLib;

/// <summary>The servers that may stand in for one that stopped answering, by how far each choice goes from it.</summary>
/// <param name="SameCountry">Of its country and its own subscription (added by hand like it, if it was).</param>
/// <param name="SameCountryElsewhere">Of its country but another subscription: another operator, so only with the person's word.</param>
/// <param name="OtherCountries">Of its own subscription in other countries, offered only with the country named.</param>
public sealed record V2pnReplacements(List<ProfileItem> SameCountry, List<ProfileItem> SameCountryElsewhere, List<ProfileItem> OtherCountries);

/// <summary>
/// V2pn: which server "Fastest" means, and which servers a quick recheck tests, as plain functions with tests. They lived
/// in the sidebar's view model and the main window, where nothing tested them, though "Fastest" connects to what they
/// pick.
/// </summary>
public static class V2pnServerPicker
{
    /// <summary>At most this many servers a quick recheck before "Fastest" tests.</summary>
    public const int MaxCandidates = 24;

    /// <summary>The quickest servers of the last test that a quick recheck takes, before favorites and recent ones.</summary>
    public const int QuickestCandidates = 12;

    /// <summary>How many servers "Recent" keeps.</summary>
    public const int MaxRecent = 8;

    /// <summary>
    /// Results this much older than the newest one do not compete with it: a quick recheck of a couple of dozen servers
    /// would otherwise lose to a server whose quick answer came hours ago, on another network.
    /// </summary>
    public static readonly TimeSpan FreshWindow = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Where to look for another server when <paramref name="current"/> stopped answering. V2pn switches by itself
    /// only within <see cref="V2pnReplacements.SameCountry"/>: traffic that moved to another subscription moved to
    /// another operator (a free list tried once, say), and the person did not choose that. A server a partner hides
    /// (<paramref name="hidden"/>) is never offered.
    /// </summary>
    public static V2pnReplacements Replacements(ProfileItem current, IEnumerable<ProfileItem> all,
        Func<ProfileItem, string?> country, Func<ProfileItem, bool> hidden)
    {
        var code = country(current);
        var others = all.Where(p => p.IndexId != current.IndexId && !hidden(p)).ToList();
        bool Own(ProfileItem p) => string.Equals(p.Subid ?? string.Empty, current.Subid ?? string.Empty, StringComparison.Ordinal);
        bool Here(ProfileItem p) => code.IsNotEmpty() && string.Equals(country(p), code, StringComparison.OrdinalIgnoreCase);
        return new V2pnReplacements(
            others.Where(p => Own(p) && Here(p)).ToList(),
            others.Where(p => !Own(p) && Here(p)).ToList(),
            current.Subid.IsNotEmpty() ? others.Where(p => Own(p) && !Here(p)).ToList() : []);
    }

    /// <summary>
    /// The quickest server by the last results. A server that failed most of its checks is passed over even when its
    /// last answer was quick (<paramref name="unreliable"/>); when every answering server is so, the quickest of them
    /// still counts. With <paramref name="measuredAt"/>, only results within <see cref="FreshWindow"/> of the newest
    /// answer compete; a result with no time counts as old, and when no answer has a time all of them compete.
    /// </summary>
    public static T? PickFastest<T>(IEnumerable<T> items, Func<T, int> delay, Func<T, bool> unreliable,
        Func<T, DateTime?>? measuredAt = null) where T : class
    {
        var answered = items.Where(m => delay(m) > 0).ToList();
        if (measuredAt != null && answered.Select(measuredAt).Max() is { } newest)
        {
            answered = answered.Where(m => measuredAt(m) is { } at && newest - at <= FreshWindow).ToList();
        }
        return answered.Where(m => !unreliable(m)).MinBy(delay) ?? answered.MinBy(delay);
    }

    /// <summary>
    /// What a quick recheck before "Fastest" tests: the servers that were quickest last time, then favorites and recent
    /// ones, each once, at most <see cref="MaxCandidates"/>. <paramref name="distinct"/> drops entries of one connection.
    /// </summary>
    public static List<T> Candidates<T>(IEnumerable<T> all, IEnumerable<T> favorites, IReadOnlyCollection<string> recent,
        Func<T, string> id, Func<T, int> delay, Func<IEnumerable<T>, IEnumerable<T>> distinct)
    {
        var list = all.ToList();
        return distinct(list.Where(m => delay(m) > 0).OrderBy(delay).Take(QuickestCandidates)
                .Concat(favorites)
                .Concat(list.Where(m => recent.Contains(id(m)))))
            .GroupBy(id)
            .Select(g => g.First())
            .Take(MaxCandidates)
            .ToList();
    }

    /// <summary>
    /// Puts <paramref name="indexId"/> first in <paramref name="recent"/> (newest first, at most <see cref="MaxRecent"/>).
    /// False when nothing changed: no server, or it is already first.
    /// </summary>
    public static bool Remember(List<string> recent, string? indexId)
    {
        if (indexId.IsNullOrEmpty() || recent.FirstOrDefault() == indexId)
        {
            return false;
        }
        recent.Remove(indexId);
        recent.Insert(0, indexId);
        if (recent.Count > MaxRecent)
        {
            recent.RemoveRange(MaxRecent, recent.Count - MaxRecent);
        }
        return true;
    }
}
