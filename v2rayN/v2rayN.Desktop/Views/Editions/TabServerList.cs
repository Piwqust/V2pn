using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>
/// The provider's servers by what their names say, and its pools as one row each: "AUTO · 1/54" … "54/54" is one choice
/// for a person, as in V2pn's own list (<see cref="ServerNames.SplitSeries"/>).
/// </summary>
public static class TabServerList
{
    /// <summary>
    /// The servers by their places: "Франкфурт, Германия" where the name or the provider says the city, else the country and what
    /// the name adds to it. Two in one city are told apart by their own names; those of a pool all have the pool's name.
    /// </summary>
    /// <param name="describe">What the provider itself says of a server, by its name and address; null without it.</param>
    public static List<(ProfileItemModel Model, TabServer Shown)> Named(IReadOnlyList<ProfileItemModel> models, Func<ProfileItemModel, V2pnServerNote?> describe)
    {
        var (series, _) = ServerNames.SplitSeries(models);
        var pools = series.SelectMany(s => s.Members.Select(m => (m.IndexId, Pool: s))).ToDictionary(p => p.IndexId, p => p.Pool);
        var list = models.Select(m =>
        {
            var pool = pools.GetValueOrDefault(m.IndexId);
            var note = describe(m);
            var code = note?.Country?.ToUpperInvariant() ?? (pool != null ? pool.Code : CountryResolver.Resolve(m.Remarks));
            var country = WorldMap.Instance.Get(code)?.Name;
            var own = pool?.Name ?? ServerNames.TrimLeadingSymbols(CountryResolver.ServerName(m));
            var rest = country == null ? own : CountryResolver.WithoutCountry(own, code);
            var place = MapCities.Find(note?.City ?? pool?.Name ?? m.Remarks, code);
            var city = place?.Name ?? note?.City;
            return (Model: m, Own: rest, Shown: new TabServer(m.IndexId, city ?? country ?? own, city != null ? country : country != null && rest != own ? rest : null,
                code, place, 0, false, false, note?.Load, note?.Purposes ?? []) { Pool = pool == null ? null : new TabPool(pool.Key, pool.Members.Count) });
        }).ToList();
        var twice = list.GroupBy(s => (s.Shown.City, s.Shown.Country)).Where(g => g.Select(s => s.Shown.Key).Distinct().Count() > 1)
            .SelectMany(g => g).Select(s => s.Model.IndexId).ToHashSet();
        return list.Select(s => (s.Model, twice.Contains(s.Model.IndexId) && s.Own != s.Shown.City ? s.Shown with { Country = s.Own } : s.Shown)).ToList();
    }

    /// <summary>
    /// One row for a pool, where its first server stood. It stands for the server of the pool in use, else for the quickest
    /// one known, so choosing it connects to that.
    /// </summary>
    public static List<TabServer> Fold(IReadOnlyList<TabServer> servers)
    {
        var pools = servers.Where(v => v.Pool != null).GroupBy(v => v.Key).ToDictionary(g => g.Key, g => g.ToList());
        var rows = new List<TabServer>();
        foreach (var server in servers)
        {
            if (server.Pool is not { } pool)
            {
                rows.Add(server);
            }
            else if (pools.Remove(server.Key, out var members))
            {
                var best = members.FirstOrDefault(v => v.Selected) ?? members.Where(v => v.Delay > 0).MinBy(v => v.Delay) ?? members[0];
                rows.Add(best with { Favorite = members.Any(v => v.Favorite), Pool = pool with { Online = members.Count(v => v.Delay > 0), Measured = members.All(v => v.Delay != 0) } });
            }
        }
        return rows;
    }
}
