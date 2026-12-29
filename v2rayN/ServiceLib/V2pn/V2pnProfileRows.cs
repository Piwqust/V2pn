namespace ServiceLib;

// Accessed on the UI thread, like the observable collection itself. A profile ID is fixed for
// the lifetime of a row. A refresh can replace every row while a ping run is still in flight.
internal sealed class V2pnProfileRows
{
    private readonly BulkObservableCollection<ProfileItemModel> _rows;
    private Dictionary<string, ProfileItemModel>? _index;

    internal V2pnProfileRows(BulkObservableCollection<ProfileItemModel> rows)
    {
        _rows = rows;
        rows.CollectionChanged += (_, _) => _index = null;
    }

    internal ProfileItemModel? Find(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (_index == null)
        {
            var index = new Dictionary<string, ProfileItemModel>(_rows.Count, StringComparer.Ordinal);
            foreach (var row in _rows)
            {
                if (!string.IsNullOrEmpty(row.IndexId))
                    index.TryAdd(row.IndexId, row); // preserve FirstOrDefault for repeated IDs
            }
            _index = index;
        }
        return _index.GetValueOrDefault(id);
    }

    internal static (Dictionary<string, int> Counts, List<ProfileItemModel> Favorites) Navigation(
        IEnumerable<ProfileItemModel> all, IEnumerable<ProfileExItem> metadata, string? activeId,
        Func<ProfileItemModel, bool> hidden)
    {
        // The metadata comes from ProfileExManager's dictionary, one record per ID.
        var starred = metadata.Where(item => item.IsFavorite).ToDictionary(item => item.IndexId);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var favorites = new List<ProfileItemModel>(starred.Count);
        foreach (var row in all)
        {
            if (hidden(row)) continue;
            var sub = row.Subid ?? string.Empty;
            counts[sub] = counts.GetValueOrDefault(sub) + 1;
            if (!starred.TryGetValue(row.IndexId, out var extra)) continue;
            favorites.Add(new ProfileItemModel
            {
                IndexId = row.IndexId, ConfigType = row.ConfigType, Remarks = row.Remarks,
                Address = row.Address, Port = row.Port, Network = row.Network,
                StreamSecurity = row.StreamSecurity, Subid = row.Subid, SubRemarks = row.SubRemarks,
                IsActive = row.IndexId == activeId, IsFavorite = true, Sort = extra.Sort,
                Delay = extra.Delay, DelayVal = extra.Delay != 0 ? $"{extra.Delay}" : string.Empty,
            });
        }
        // OrderBy is stable. Equal sort values retain the provider's original order.
        return (counts, favorites.OrderBy(row => row.Sort).ToList());
    }
}
