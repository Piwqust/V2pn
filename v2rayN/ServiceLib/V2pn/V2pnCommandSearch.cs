namespace ServiceLib;

/// <summary>Short-lived search over the current tab. Only format rows reached by the user's query.</summary>
public sealed class V2pnCommandSearch(IReadOnlyList<ProfileItemModel> servers, Func<ProfileItemModel, string> format)
{
    private readonly List<string> _names = [];

    public IEnumerable<(string Id, string Name)> Matches(string query, int limit)
    {
        if (limit <= 0) yield break;
        for (var i = 0; i < servers.Count; i++)
        {
            if (_names.Count == i) _names.Add(format(servers[i]));
            var name = _names[i];
            if (!name.Contains(query, StringComparison.CurrentCultureIgnoreCase)) continue;
            yield return (servers[i].IndexId, name);
            if (--limit == 0) yield break;
        }
    }
}
