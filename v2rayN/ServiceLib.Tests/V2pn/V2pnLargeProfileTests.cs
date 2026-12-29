namespace ServiceLib.Tests.V2pn;

public class V2pnLargeProfileTests
{
    [Test]
    [Arguments(5000)]
    [Arguments(10000)]
    public async Task LargeListProcessesEveryServerOncePerOperation(int size)
    {
        var models = Enumerable.Range(0, size).Select(i => new ProfileItemModel
        {
            IndexId = $"node-{i}", Subid = $"group-{i % 20}", Remarks = $"server {i}",
        }).ToList();
        var extras = models.Select((row, i) => new ProfileExItem
        {
            IndexId = row.IndexId, Sort = i, IsFavorite = i % 4 == 0,
        }).ToList();
        var table = new BulkObservableCollection<ProfileItemModel>(models);
        var index = new V2pnProfileRows(table);
        var old = Enumerable.Range(0, size).Select(i => Server($"old-{i}", i)).ToList();
        var fresh = Enumerable.Range(0, size).Reverse().Select(i => Server($"new-{i}", i)).ToList();

        using var db = new SQLiteConnection(":memory:", false);
        db.CreateTable<ProfileItem>();
        db.CreateTable<SubItem>();
        db.Execute("""
            WITH RECURSIVE n(i) AS (SELECT 0 UNION ALL SELECT i + 1 FROM n WHERE i + 1 < ?)
            INSERT INTO ProfileItem (IndexId, Remarks, Address, Subid)
            SELECT 'node-' || i, 'server ' || i, 'host-' || i || '.test', 'group-' || (i % 20) FROM n
            """, size);
        var (sql, args) = ConfigDbQuery.ProfileModelsQuery(null, "host-49");
        var (hits, search) = Measure(() => db.Query<ProfileItemModel>(sql, args));
        var visited = 0;
        var ((counts, favorites), grouping) = Measure(() =>
        {
            visited = 0;
            return V2pnProfileRows.Navigation(models, extras, null, _ => { visited++; return false; });
        });
        var (found, lookup) = Measure(() =>
        {
            table.ReplaceRange(models); // include invalidation and index construction on every pass
            var count = 0;
            for (var i = size - 1; i >= 0; i--)
            {
                if (ReferenceEquals(index.Find(models[i].IndexId), models[i])) count++;
            }
            return count;
        });
        var (matched, refresh) = Measure(() => ConfigDbHandler.MatchRefreshRows(old, fresh));
        var (duplicates, dedup) = Measure(() => ConfigDbHandler.DuplicateProfiles(old.Concat(fresh)));
        Console.WriteLine($"profiles={size} search={search:F2}ms groups={grouping:F2}ms lookup={lookup:F2}ms match={refresh:F2}ms dedup={dedup:F2}ms");

        await hits.Count.Should().BeEqualTo(111); // 49, 490..499 and 4900..4999
        await visited.Should().BeEqualTo(size);
        await counts.Count.Should().BeEqualTo(20);
        await counts.Values.Sum().Should().BeEqualTo(size);
        await favorites.Count.Should().BeEqualTo(size / 4);
        await found.Should().BeEqualTo(size);
        await matched.Count.Should().BeEqualTo(size);
        await matched.All(p => p.Fresh.Address == p.Old.Address).Should().BeTrue();
        await duplicates.SequenceEqual(fresh).Should().BeTrue();
    }

    // Informational only: assert correctness, never an absolute deadline on shared CI runners.
    private static (T Result, double MedianMs) Measure<T>(Func<T> operation)
    {
        var result = operation(); // warm-up
        var samples = new double[5];
        for (var i = 0; i < samples.Length; i++)
        {
            var start = Stopwatch.GetTimestamp();
            result = operation();
            samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Array.Sort(samples);
        return (result, samples[samples.Length / 2]);
    }

    [Test]
    public async Task AResetOrAnEditNeverReturnsThePreviousRow()
    {
        var first = new ProfileItemModel { IndexId = "a" };
        var next = new ProfileItemModel { IndexId = "a" };
        var rows = new BulkObservableCollection<ProfileItemModel> { first, next };
        var index = new V2pnProfileRows(rows);
        await ReferenceEquals(index.Find("a"), first).Should().BeTrue();
        rows.RemoveAt(0);
        await ReferenceEquals(index.Find("a"), next).Should().BeTrue();
        rows.ReplaceRange([first]);
        await ReferenceEquals(index.Find("a"), first).Should().BeTrue();
        rows.Clear();
        await index.Find("a").Should().BeNull();
    }

    [Test]
    public async Task HiddenRowsStayOutOfGroupsAndFavoriteTiesKeepSourceOrder()
    {
        var rows = new[] { "one", "hidden", "two" }.Select(id => new ProfileItemModel { IndexId = id, Subid = "A" }).ToList();
        var extras = rows.Select(row => new ProfileExItem { IndexId = row.IndexId, IsFavorite = true, Sort = 5 });
        var (counts, favorites) = V2pnProfileRows.Navigation(rows, extras, "two", row => row.IndexId == "hidden");
        await counts["A"].Should().BeEqualTo(2);
        await string.Join(",", favorites.Select(row => row.IndexId)).Should().BeEqualTo("one,two");
        await favorites.Last().IsActive.Should().BeTrue();
    }

    [Test]
    public async Task SearchKeepsApostrophesAndTreatsPatternCharactersLiterally()
    {
        using var db = new SQLiteConnection(":memory:", false);
        db.CreateTable<ProfileItem>();
        db.CreateTable<SubItem>();
        var a = Server("a", 1);
        a.Subid = "O'Brien";
        a.Remarks = "O'Brien_100%!";
        var b = Server("b", 2);
        b.Subid = a.Subid;
        b.Remarks = "O'BrienX1000!";
        var c = Server("c", 3);
        c.Subid = "other";
        c.Remarks = a.Remarks;
        foreach (var row in new[] { a, b, c })
            db.Insert(row, typeof(ProfileItem));

        var (sql, args) = ConfigDbQuery.ProfileModelsQuery(a.Subid, "O'Brien_100%!");
        await db.Query<ProfileItemModel>(sql, args).Single().IndexId.Should().BeEqualTo("a");
        (sql, args) = ConfigDbQuery.ProfileModelsQuery(null, "host-2.");
        await db.Query<ProfileItemModel>(sql, args).Single().IndexId.Should().BeEqualTo("b");
        (sql, args) = ConfigDbQuery.ProfileModelsQuery(null, null);
        await db.Query<ProfileItemModel>(sql, args).Count.Should().BeEqualTo(3);
    }

    [Test]
    public async Task ExactMatchesWinBeforeRenamesAndEndpointChanges()
    {
        var old = new[] { Server("o1", 1), Server("o2", 1), Server("o3", 1) };
        var fresh = new[] { Server("n1", 1), Server("n2", 1), Server("n3", 1) };
        fresh[0].Address = " HOST-1.TEST ";
        fresh[0].Password = "changed";
        fresh[1].Remarks = "new name";
        var matches = ConfigDbHandler.MatchRefreshRows(old, fresh);
        var pairs = string.Join(",", matches.Select(pair => $"{pair.Fresh.IndexId}/{pair.Old.IndexId}"));
        await pairs.Should().BeEqualTo("n3/o1,n2/o2,n1/o3");
    }

    [Test]
    public async Task IndexedMatchingAndDuplicatesAgreeWithThePriorAlgorithm()
    {
        var random = new Random(106);
        for (var round = 0; round < 80; round++)
        {
            var old = Enumerable.Range(0, random.Next(5, 65)).Select(i => RandomServer($"old-{i}")).ToList();
            var fresh = Enumerable.Range(0, random.Next(5, 65)).Select(i => RandomServer($"new-{i}")).ToList();
            var expected = ReferenceMatches(old, fresh);
            var actual = ConfigDbHandler.MatchRefreshRows(old, fresh);
            await actual.SequenceEqual(expected).Should().BeTrue();

            var kept = new List<ProfileItem>();
            var removed = new List<ProfileItem>();
            foreach (var item in old)
            {
                if (!item.IsComplex() && kept.Any(row => ConfigDbHandler.CompareProfileItem(row, item, false)))
                    removed.Add(item);
                else
                    kept.Add(item);
            }
            await ConfigDbHandler.DuplicateProfiles(old).SequenceEqual(removed).Should().BeTrue();
        }

        ProfileItem RandomServer(string id)
        {
            var row = Server(id, random.Next(4));
            row.IsSub = random.Next(4) != 0;
            row.ConfigType = random.Next(5) switch { 0 => EConfigType.Trojan, 1 => EConfigType.PolicyGroup, _ => EConfigType.VLESS };
            row.Address = random.Next(5) switch { 0 => null!, 1 => "", 2 => row.Address.ToUpperInvariant(), _ => row.Address };
            row.Remarks = random.Next(3) == 0 ? "renamed" : "original";
            row.StreamSecurity = random.Next(2) == 0 ? "tls" : "";
            row.Password = random.Next(4) switch { 0 => null!, 1 => "", _ => "value" };
            return row;
        }
    }

    private static ProfileItem Server(string id, int number) => new()
    {
        IndexId = id, IsSub = true, ConfigType = EConfigType.VLESS, Remarks = $"server {number}",
        Address = $"host-{number}.test", Port = 443, Password = "test",
    };

    private static List<(ProfileItem, ProfileItem)> ReferenceMatches(List<ProfileItem> oldItems, List<ProfileItem> freshItems)
    {
        var free = oldItems.Where(row => row.IsSub).ToList();
        var fresh = freshItems.ToList();
        var result = new List<(ProfileItem, ProfileItem)>();
        Func<ProfileItem, ProfileItem, bool>[] rules =
        [
            (o, n) => ConfigDbHandler.CompareProfileItem(o, n, true),
            (o, n) => ConfigDbHandler.CompareProfileItem(o, n, false),
            (o, n) => o.Remarks == n.Remarks && o.ConfigType == n.ConfigType && n.Address.IsNotEmpty()
                && string.Equals(o.Address?.Trim(), n.Address.Trim(), StringComparison.OrdinalIgnoreCase) && o.Port == n.Port,
        ];
        foreach (var rule in rules)
        {
            foreach (var item in fresh.ToList())
            {
                var match = free.FirstOrDefault(o => rule(o, item));
                if (match == null) continue;
                free.Remove(match);
                fresh.Remove(item);
                result.Add((item, match));
            }
        }
        return result;
    }
}
