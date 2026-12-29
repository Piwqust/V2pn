namespace ServiceLib.Handler.Data;

public static partial class ConfigDbHandler
{
    // Both operations used a growing list with a full scan for every server. Hash only fields
    // compared by CompareProfileItem and let it decide equality, including Trojan and empty values.
    private sealed class ProfileComparer(bool remarks) : IEqualityComparer<ProfileItem>
    {
        public bool Equals(ProfileItem? x, ProfileItem? y) => CompareProfileItem(x, y, remarks);

        public int GetHashCode(ProfileItem row)
        {
            var hash = new HashCode();
            hash.Add(row.ConfigType);
            hash.Add(row.Address ?? string.Empty);
            hash.Add(row.Port);
            hash.Add(row.Username ?? string.Empty);
            hash.Add(row.Password ?? string.Empty);
            hash.Add(row.Network ?? string.Empty);
            hash.Add(row.Sni ?? string.Empty);
            hash.Add(row.PublicKey ?? string.Empty);
            hash.Add(row.ShortId ?? string.Empty);
            var transport = row.GetTransportExtra();
            hash.Add(transport.Host ?? string.Empty);
            hash.Add(transport.Path ?? string.Empty);
            hash.Add(transport.GrpcServiceName ?? string.Empty);
            if (remarks) hash.Add(row.Remarks);
            return hash.ToHashCode();
        }
    }

    // The last, least specific pass also accepts a changed password or transport.
    private sealed class EndpointComparer : IEqualityComparer<ProfileItem>
    {
        public bool Equals(ProfileItem? x, ProfileItem? y) => x != null && y != null
            && x.ConfigType == y.ConfigType && x.Port == y.Port && x.Remarks == y.Remarks
            && string.Equals(x.Address?.Trim(), y.Address?.Trim(), StringComparison.OrdinalIgnoreCase);

        public int GetHashCode(ProfileItem row) => HashCode.Combine(row.ConfigType, row.Port, row.Remarks,
            StringComparer.OrdinalIgnoreCase.GetHashCode(row.Address?.Trim() ?? string.Empty));
    }

    private static readonly ProfileComparer NamedProfile = new(true);
    private static readonly ProfileComparer SameProfile = new(false);
    private static readonly EndpointComparer SameEndpoint = new();

    internal static List<ProfileItem> DuplicateProfiles(IEnumerable<ProfileItem> ordered)
    {
        var seen = new HashSet<ProfileItem>(SameProfile);
        var duplicates = new List<ProfileItem>();
        foreach (var item in ordered)
        {
            if (!item.IsComplex() && !seen.Add(item))
                duplicates.Add(item);
        }
        return duplicates;
    }

    internal static List<(ProfileItem Fresh, ProfileItem Old)> MatchRefreshRows(
        IReadOnlyList<ProfileItem> oldItems, IReadOnlyList<ProfileItem> fresh)
    {
        var pairs = new List<(ProfileItem, ProfileItem)>();
        var usedOld = new bool[oldItems.Count];
        var usedFresh = new bool[fresh.Count];

        // A whole pass over new rows must finish before the next, weaker rule can claim an ID.
        // Each queue retains the same order as FirstOrDefault on the old, still unclaimed rows.
        Match(NamedProfile);
        Match(SameProfile);
        Match(SameEndpoint);
        return pairs;

        void Match(IEqualityComparer<ProfileItem> comparer)
        {
            if (pairs.Count == fresh.Count || pairs.Count == oldItems.Count) return;
            var free = new Dictionary<ProfileItem, Queue<int>>(comparer);
            for (var i = 0; i < oldItems.Count; i++)
            {
                var row = oldItems[i];
                if (usedOld[i] || !row.IsSub) continue;
                if (!free.TryGetValue(row, out var queue))
                    free.Add(row, queue = new Queue<int>());
                queue.Enqueue(i);
            }
            if (free.Count == 0) return;
            for (var i = 0; i < fresh.Count; i++)
            {
                var row = fresh[i];
                if (usedFresh[i] || (comparer == SameEndpoint && row.Address.IsNullOrEmpty())) continue;
                if (!free.TryGetValue(row, out var queue) || !queue.TryDequeue(out var oldIndex)) continue;
                usedOld[oldIndex] = true;
                usedFresh[i] = true;
                pairs.Add((row, oldItems[oldIndex]));
            }
        }
    }
}
