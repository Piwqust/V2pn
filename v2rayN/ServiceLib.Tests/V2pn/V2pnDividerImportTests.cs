using ServiceLib.Tests.CoreConfig;

namespace ServiceLib.Tests.V2pn;

/// <summary>A provider's dividers ("↓ Обход ↓" on 127.0.0.1) are not taken for servers.</summary>
[NotInParallel]
public class V2pnDividerImportTests
{
    private const string Uuid = "b2e8239e-93c1-4ceb-8f30-c94cb3179d7f";

    private static string Link(string host, int port, string remarks) =>
        $"vless://{Uuid}@{host}:{port}?encryption=none&security=none&type=xhttp#{Uri.EscapeDataString(remarks)}";

    private static readonly string Answer = string.Join("\n",
        Link("127.0.0.1", 101, "↓ Лучше для iPhone ↓"),
        Link("a.example", 443, "Germany"),
        Link("127.0.0.1", 102, "↓ Обычные серверы ↓"),
        Link("127.0.0.1", 10809, "My relay"));

    private static async Task<List<string>> ImportAsync(bool isSub)
    {
        var config = CoreConfigTestFactory.CreateConfig();
        CoreConfigTestFactory.BindAppManagerConfig(config);
        SQLiteHelper.Instance.CreateTable<SubItem>();
        SQLiteHelper.Instance.CreateTable<ProfileItem>();
        SQLiteHelper.Instance.CreateTable<ProfileExItem>();
        var subId = $"sub-{Guid.NewGuid():N}";
        await SQLiteHelper.Instance.ReplaceAsync(new SubItem { Id = subId, Remarks = "sub", Url = "http://127.0.0.1/sub" });

        await ConfigDbHandler.AddBatchServers(Answer, subId, isSub);

        return (await ConfigDbQuery.ProfileItems(subId))!.Select(t => t.Remarks).Order().ToList();
    }

    [Test]
    public async Task FromASubscription_TheyAreLeftOut_AndALocalRelayStays()
    {
        await (await ImportAsync(isSub: true)).Should().BeEquivalentTo(["Germany", "My relay"]);
    }

    [Test]
    public async Task OneStoredBeforeAndChosen_GoesAtTheNextUpdate()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        CoreConfigTestFactory.BindAppManagerConfig(config);
        SQLiteHelper.Instance.CreateTable<SubItem>();
        SQLiteHelper.Instance.CreateTable<ProfileItem>();
        SQLiteHelper.Instance.CreateTable<ProfileExItem>();
        var subId = $"sub-{Guid.NewGuid():N}";
        await SQLiteHelper.Instance.ReplaceAsync(new SubItem { Id = subId, Remarks = "sub", Url = "http://127.0.0.1/sub" });
        var stored = new ProfileItem
        {
            IndexId = $"old-{Guid.NewGuid():N}",
            Subid = subId,
            IsSub = true,
            ConfigType = EConfigType.VLESS,
            Remarks = "↓ Лучше для iPhone ↓",
            Address = "127.0.0.1",
            Port = 101,
            Password = Uuid,
        };
        await SQLiteHelper.Instance.ReplaceAsync(stored);
        config.IndexId = stored.IndexId;

        await ConfigDbHandler.AddBatchServers(Answer, subId, true);

        var left = (await ConfigDbQuery.ProfileItems(subId))!.Select(t => t.Remarks).Order().ToList();
        await left.Should().BeEquivalentTo(["Germany", "My relay"]);
    }

    [Test]
    public async Task PastedByHand_EverythingStays()
    {
        await (await ImportAsync(isSub: false)).Count.Should().BeEqualTo(4);
    }
}
