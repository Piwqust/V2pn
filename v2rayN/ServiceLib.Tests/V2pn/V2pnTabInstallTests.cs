namespace ServiceLib.Tests.V2pn;

/// <summary>
/// A provider's own tab is installed by a button: the question is answered from the signed index, the pack is downloaded
/// only after a yes, the tab stays without a subscription, a new version never swaps the open one, and deleting it
/// leaves the subscriptions alone.
/// </summary>
public class V2pnTabInstallTests
{
    private static readonly DateTimeOffset T = new(2026, 11, 15, 8, 0, 0, TimeSpan.Zero);
    private const string Sub = "https://sub.kontur.example/s/abc";

    private readonly ECDsa _hub = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly ECDsa _rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly TestSites _sites = new();
    private readonly List<string?> _subs = [];
    private DateTime _now = new(2026, 11, 15, 9, 0, 0, DateTimeKind.Utc);

    private static string Public(ECDsa key) => Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());

    private static JsonObject TabJson(string home = "Обзор") => new()
    {
        ["v"] = 1,
        ["version"] = "1.2",
        ["nav"] = "left",
        ["look"] = new JsonObject
        {
            ["colors"] = new JsonObject { ["bg"] = "#E6E9EC", ["card"] = "#FFFFFF", ["ink"] = "#12161A", ["accent"] = "#2F4DFF", ["extra"] = "#C9D3FF" },
            ["text"] = "Geist",
            ["head"] = "Geist",
            ["radius"] = 12,
            ["gap"] = 10,
        },
        ["words"] = new JsonObject { ["off"] = "Отключено", ["wait"] = "Подключаемся", ["on"] = "Подключено", ["go"] = "Подключиться", ["cancel"] = "Отменить", ["stop"] = "Отключиться" },
        ["pages"] = new JsonArray(new JsonObject
        {
            ["id"] = "home",
            ["name"] = home,
            ["icon"] = "home",
            ["blocks"] = new JsonArray(new JsonObject { ["id"] = "a", ["kind"] = "connect", ["w"] = 4, ["h"] = 5 }),
        }),
    };

    /// <summary>A square PNG as far as its header goes: V2pn reads only the size of it.</summary>
    private static byte[] Png(int side, int length = 64)
    {
        var bytes = new byte[length];
        new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(bytes, 0);
        bytes[18] = (byte)(side >> 8 & 0xFF);
        bytes[19] = (byte)(side & 0xFF);
        bytes[22] = (byte)(side >> 8 & 0xFF);
        bytes[23] = (byte)(side & 0xFF);
        return bytes;
    }

    /// <summary>The provider as tools/partner.cs would publish it, from a folder.</summary>
    private static V2pnPublishedPartner Provider(string home = "Обзор", byte[]? mark = null, bool tab = true, string until = "2027-11-01", string[]? grants = null,
        string[]? domains = null)
    {
        var parent = Path.Combine(Path.GetTempPath(), "v2pn-tab-src-" + Guid.NewGuid().ToString("N"));
        var dir = Path.Combine(parent, "kontur");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "mark.png"), mark ?? Png(128));
            File.WriteAllText(Path.Combine(dir, "listing.json"), new JsonObject
            {
                ["id"] = "kontur",
                ["name"] = "Контур",
                ["domains"] = new JsonArray((domains ?? ["sub.kontur.example"]).Select(d => (JsonNode)d).ToArray()),
                ["grants"] = new JsonArray((grants ?? ["edition", "account"]).Select(g => (JsonNode)g).ToArray()),
                ["until"] = until,
            }.ToJsonString());
            var pack = new JsonObject
            {
                ["schema"] = 1,
                ["id"] = "kontur",
                ["name"] = "Контур",
                ["brand"] = new JsonObject { ["accent"] = "#2F4DFF", ["mark"] = "mark.png" },
            };
            if (tab)
            {
                pack["tab"] = TabJson(home);
            }
            V2pnPackWriter.Write(dir, pack);
            return V2pnPartnerPublisher.Build(dir, TestPartner.Today, out var error) ?? throw new InvalidOperationException(error);
        }
        finally
        {
            Directory.Delete(parent, true);
        }
    }

    private void Publish(V2pnPublishedPartner provider, int day = 0, string source = TestSites.Hub, ECDsa? key = null)
    {
        _sites.Publish(source, key ?? _hub, T.AddDays(day), (provider.Listing, provider.Zip));
        if (provider.Mark != null)
        {
            _sites.Put(source, provider.Listing.Tab!.Mark!.Name, provider.Mark);
        }
    }

    private V2pnPartners Manager(string root, V2pnEdition? edition = null) =>
        new([Public(_rootKey)], () => root, edition ?? new V2pnEdition(null), [Public(_hub)])
        {
            Fetch = _sites.FetchAsync,
            Sources = [TestSites.Hub, TestSites.GitHub],
            SubscriptionUrls = () => Task.FromResult<IReadOnlyList<string?>>(_subs.ToList()),
            Today = () => TestPartner.Today,
            Now = () => _now,
        };

    private static string NewRoot() => Path.Combine(Path.GetTempPath(), "v2pn-tab-" + Guid.NewGuid().ToString("N"));

    private static void Delete(string root)
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }

    private int Downloads() => _sites.Asked.Count(u => u.EndsWith("partner-kontur.zip", StringComparison.Ordinal));

    [Test]
    public async Task Index_SaysWhatTheTabIs_AndOldPartnersHaveNone()
    {
        var provider = Provider();
        var json = V2pnPartnerPublisher.IndexBytes([provider.Listing], T);
        var read = V2pnPartnerTrust.ReadIndex(json, TestPartner.Sign(_hub, json), [], [Public(_hub)], out _)!.Get("kontur")!;

        await read.Tab!.Screens.Should().BeEqualTo(1);
        await read.Tab.Accent.Should().BeEqualTo("#2F4DFF");
        await read.Tab.Mark!.Name.Should().BeEqualTo("mark-kontur.png");
        await read.Tab.Mark.Size.Should().BeEqualTo(64);
        await (Provider(tab: false).Listing.Tab == null).Should().BeTrue();
        // A mark too large to send before the person said yes stays in the pack alone.
        var heavy = Provider(mark: Png(256, V2pnPartnerTrust.MaxMarkBytes + 1));
        await (heavy.Listing.Tab!.Mark == null).Should().BeTrue();
        await heavy.Notes.Any(n => n.Contains("128 KB")).Should().BeTrue();

        foreach (var (what, change) in new (string, Action<JsonObject>)[]
                 {
                     ("no screens", t => t.Remove("screens")),
                     ("too many screens", t => t["screens"] = 7),
                     ("screens in words", t => t["screens"] = "5"),
                 })
        {
            var root = (JsonObject)JsonNode.Parse(json)!;
            change((JsonObject)root["partners"]![0]!["tab"]!);
            var bytes = Encoding.UTF8.GetBytes(root.ToJsonString());
            var index = V2pnPartnerTrust.ReadIndex(bytes, TestPartner.Sign(_hub, bytes), [], [Public(_hub)], out _)!;
            await (what, index.Partners.Count, index.Get("kontur")?.Tab == null).Should().BeEqualTo((what, 1, true));
        }
        // Another provider's picture, a path and a size over the limit are no mark; the tab stands.
        foreach (var change in new Action<JsonObject>[]
                 {
                     m => m["file"] = "mark-other.png", m => m["file"] = "../mark-kontur.png", m => m["file"] = "mark-kontur.svg",
                     m => m["size"] = V2pnPartnerTrust.MaxMarkBytes + 1, m => m["sha256"] = "00",
                 })
        {
            var root = (JsonObject)JsonNode.Parse(json)!;
            change((JsonObject)root["partners"]![0]!["tab"]!["mark"]!);
            var bytes = Encoding.UTF8.GetBytes(root.ToJsonString());
            var tab = V2pnPartnerTrust.ReadIndex(bytes, TestPartner.Sign(_hub, bytes), [], [Public(_hub)], out _)!.Get("kontur")!.Tab!;
            await (tab.Screens == 1 && tab.Mark == null).Should().BeTrue();
        }
    }

    [Test]
    public async Task WriteOut_PutsTheMarkBesideTheZip_AndTakesItAwayWithTheProvider()
    {
        var dir = NewRoot();
        try
        {
            var provider = Provider();
            V2pnPartnerPublisher.WriteOut(dir, new V2pnPublication(V2pnPartnerPublisher.IndexBytes([provider.Listing], T), [provider], [], []), _rootKey);
            await File.ReadAllBytes(Path.Combine(dir, "mark-kontur.png")).SequenceEqual(provider.Mark!).Should().BeTrue();
            V2pnPartnerPublisher.WriteOut(dir, new V2pnPublication(V2pnPartnerPublisher.IndexBytes([], T), [], [], []), _rootKey);
            await File.Exists(Path.Combine(dir, "mark-kontur.png")).Should().BeFalse();
        }
        finally
        {
            Delete(dir);
        }
    }

    [Test]
    public async Task Offer_IsAnsweredFromTheIndexAlone_AndNothingIsDownloadedOrRecorded()
    {
        var root = NewRoot();
        try
        {
            var provider = Provider();
            Publish(provider);
            var manager = Manager(root);

            var offer = await manager.OfferTabAsync("kontur", Sub);
            await offer.State.Should().BeEqualTo(V2pnTabOfferState.Ready);
            await offer.Installed.Should().BeFalse();
            await offer.Listing!.Zip.Size.Should().BeEqualTo(provider.Zip.Length);
            // The button without a subscription asks for the same tab.
            await (await manager.OfferTabAsync("kontur")).State.Should().BeEqualTo(V2pnTabOfferState.Ready);
            // Another provider's subscription under Kontur's name.
            await (await manager.OfferTabAsync("kontur", "https://sub.other.example/s")).State.Should().BeEqualTo(V2pnTabOfferState.Foreign);
            await (await manager.OfferTabAsync("nobody")).State.Should().BeEqualTo(V2pnTabOfferState.Unknown);
            await (await manager.OfferTabAsync("../x")).State.Should().BeEqualTo(V2pnTabOfferState.Unknown);

            await (await manager.TabMarkAsync(offer.Listing))!.SequenceEqual(provider.Mark!).Should().BeTrue();
            _sites.Put(TestSites.Hub, "mark-kontur.png", Png(200));
            await (await manager.TabMarkAsync(offer.Listing) == null).Should().BeTrue();

            await Downloads().Should().BeEqualTo(0);
            await manager.Edition.Any.Should().BeFalse();
            await manager.All.Count.Should().BeEqualTo(0);
        }
        finally
        {
            Delete(root);
        }
    }

    [Test]
    public async Task Offer_SaysWhyThereIsNone()
    {
        var root = NewRoot();
        try
        {
            var manager = Manager(root);
            await (await manager.OfferTabAsync("kontur")).State.Should().BeEqualTo(V2pnTabOfferState.NoIndex);
            // With no index at all the next press asks again, without the minute a link for an unknown provider waits.
            Publish(Provider(tab: false));
            await (await manager.OfferTabAsync("kontur")).State.Should().BeEqualTo(V2pnTabOfferState.NoTab);

            Publish(Provider(), day: 1);
            await (await manager.OfferTabAsync("kontur")).State.Should().BeEqualTo(V2pnTabOfferState.NoTab);
            _now = _now.AddMinutes(2);
            await (await manager.OfferTabAsync("kontur")).State.Should().BeEqualTo(V2pnTabOfferState.Ready);

            manager.Today = () => new DateOnly(2027, 11, 2);
            await (await manager.OfferTabAsync("kontur")).State.Should().BeEqualTo(V2pnTabOfferState.Expired);
        }
        finally
        {
            Delete(root);
        }
    }

    [Test]
    public async Task Offer_DoesNotWaitForASourceThatNeverAnswers()
    {
        var root = NewRoot();
        try
        {
            Publish(Provider());
            var manager = Manager(root);
            manager.Fetch = async (url, token) =>
            {
                if (url.StartsWith(TestSites.GitHub, StringComparison.Ordinal))
                {
                    await Task.Delay(TimeSpan.FromMinutes(1), token);
                }
                return await _sites.FetchAsync(url, token);
            };
            var clock = Stopwatch.StartNew();
            await (await manager.OfferTabAsync("kontur", Sub)).State.Should().BeEqualTo(V2pnTabOfferState.Ready);
            await (clock.Elapsed < TimeSpan.FromSeconds(20)).Should().BeTrue();
        }
        finally
        {
            Delete(root);
        }
    }

    [Test]
    public async Task Install_BringsTheTab_WhichStaysWithoutASubscription_AndAcrossRestarts()
    {
        var root = NewRoot();
        try
        {
            Publish(Provider());
            (List<string> SignedIn, string? Tab) saved = ([], null);
            V2pnEdition Edition() => new(null, saved.SignedIn, saved.Tab, e => saved = (e.SignedIn.ToList(), e.SavedTab));
            var manager = Manager(root, Edition());
            var offer = await manager.OfferTabAsync("kontur");

            var partner = (await manager.InstallTabAsync(offer.Listing!))!;
            await partner.Pack.Tab!.Version.Should().BeEqualTo("1.2");
            await manager.Edition.Open("kontur").Should().BeTrue();
            await (await manager.OfferTabAsync("kontur", Sub)).Installed.Should().BeTrue();
            await Downloads().Should().BeEqualTo(1);

            // Nothing of it is in the list of subscriptions: the tab has its sign-in.
            await manager.PruneAsync();
            await (manager.Get("kontur") != null).Should().BeTrue();
            var again = Manager(root, Edition());
            await again.LoadAsync();
            await again.PruneAsync();
            await (again.Get("kontur")?.Pack.Tab != null).Should().BeTrue();
            await again.Edition.Tab.Should().BeEqualTo("kontur");
        }
        finally
        {
            Delete(root);
        }
    }

    [Test]
    public async Task Install_OfAPackTheIndexDoesNotName_RecordsNothing()
    {
        var root = NewRoot();
        try
        {
            Publish(Provider());
            var manager = Manager(root);
            var offer = await manager.OfferTabAsync("kontur");
            _sites.Put(TestSites.Hub, "partner-kontur.zip", Provider("Другое").Zip);

            await (await manager.InstallTabAsync(offer.Listing!) == null).Should().BeTrue();
            await manager.Edition.Any.Should().BeFalse();
            await manager.All.Count.Should().BeEqualTo(0);
        }
        finally
        {
            Delete(root);
        }
    }

    [Test]
    public async Task Install_TakesTheOnePublishedSinceTheQuestion_UnlessItMayDoMore()
    {
        var root = NewRoot();
        try
        {
            Publish(Provider());
            var manager = Manager(root);
            var offer = await manager.OfferTabAsync("kontur");
            Publish(Provider("Главное"), day: 1);
            await (await manager.InstallTabAsync(offer.Listing!))!.Pack.Tab!.Pages[0].Name.Should().BeEqualTo("Главное");

            await manager.RemoveTabAsync("kontur");
            _now = _now.AddMinutes(2);
            var second = await manager.OfferTabAsync("kontur");
            Publish(Provider("Третье", grants: ["edition", "account", "lock"]), day: 2);
            // The person was not told of closed settings: they are asked again, not served something else.
            await (await manager.InstallTabAsync(second.Listing!) == null).Should().BeTrue();
            await manager.Edition.Any.Should().BeFalse();
        }
        finally
        {
            Delete(root);
        }
    }

    [Test]
    public async Task NewVersion_WaitsWhileTheTabIsOpen_AndTakesItsPlaceAtTheNextStart()
    {
        var root = NewRoot();
        try
        {
            Publish(Provider());
            (List<string> SignedIn, string? Tab) saved = ([], null);
            V2pnEdition Edition() => new(null, saved.SignedIn, saved.Tab, e => saved = (e.SignedIn.ToList(), e.SavedTab));
            var manager = Manager(root, Edition());
            await manager.InstallTabAsync((await manager.OfferTabAsync("kontur")).Listing!);
            manager.Edition.Open("kontur");

            Publish(Provider("Новое"), day: 1);
            await manager.RefreshAsync(forceIndex: true);
            await manager.Get("kontur")!.Pack.Tab!.Pages[0].Name.Should().BeEqualTo("Обзор");
            await manager.HasWaitingTab("kontur").Should().BeTrue();
            // Asked again, it is not downloaded again.
            var downloads = Downloads();
            await manager.RefreshAsync(forceIndex: true);
            await Downloads().Should().BeEqualTo(downloads);

            var next = Manager(root, Edition());
            await next.LoadAsync();
            await next.Get("kontur")!.Pack.Tab!.Pages[0].Name.Should().BeEqualTo("Новое");
            await next.HasWaitingTab("kontur").Should().BeFalse();
            await Directory.Exists(Path.Combine(root, ".next")).Should().BeFalse();
            await Downloads().Should().BeEqualTo(downloads);
        }
        finally
        {
            Delete(root);
        }
    }

    [Test]
    public async Task NewVersion_IsTakenAtOnce_WhenNobodyLooksAtTheTab_OrThePersonAsks()
    {
        var root = NewRoot();
        try
        {
            Publish(Provider());
            var manager = Manager(root);
            await manager.InstallTabAsync((await manager.OfferTabAsync("kontur")).Listing!);

            Publish(Provider("Второе"), day: 1);
            await manager.RefreshAsync(forceIndex: true);
            await manager.Get("kontur")!.Pack.Tab!.Pages[0].Name.Should().BeEqualTo("Второе");

            manager.Edition.Open("kontur");
            await (await manager.UpdateTabAsync("kontur")).Should().BeEqualTo(V2pnTabUpdate.Latest);
            Publish(Provider("Третье"), day: 2);
            await (await manager.UpdateTabAsync("kontur")).Should().BeEqualTo(V2pnTabUpdate.Updated);
            await manager.Get("kontur")!.Pack.Tab!.Pages[0].Name.Should().BeEqualTo("Третье");

            _sites.Clear(TestSites.Hub);
            await (await manager.UpdateTabAsync("kontur")).Should().BeEqualTo(V2pnTabUpdate.Failed);
            await manager.Get("kontur")!.Pack.Tab!.Pages[0].Name.Should().BeEqualTo("Третье");
        }
        finally
        {
            Delete(root);
        }
    }

    [Test]
    public async Task Remove_TakesTheFilesAndTheRecord_AndTheSubscriptionIsLikeAnyOther()
    {
        var root = NewRoot();
        try
        {
            Publish(Provider());
            _subs.Add(Sub);
            // The worst case: an older build's marker said the same.
            var edition = new V2pnEdition("kontur");
            var manager = Manager(root, edition);
            await manager.InstallTabAsync((await manager.OfferTabAsync("kontur", Sub)).Listing!);
            edition.Open("kontur");
            await (manager.ForUrl(Sub) != null).Should().BeTrue();
            var removed = 0;
            manager.Removed += (_, _) => removed++;

            await manager.RemoveTabAsync("kontur");
            await edition.Any.Should().BeFalse();
            await (edition.Tab == null).Should().BeTrue();
            await (manager.Get("kontur") == null && manager.ForUrl(Sub) == null).Should().BeTrue();
            await Directory.Exists(Path.Combine(root, "kontur")).Should().BeFalse();
            // The person did it: nobody has to tell them that the provider is gone.
            await removed.Should().BeEqualTo(0);
            await manager.RefreshAsync(forceIndex: true);
            await manager.All.Count.Should().BeEqualTo(0);

            // The same button puts it back.
            await (await manager.InstallTabAsync((await manager.OfferTabAsync("kontur", Sub)).Listing!) != null).Should().BeTrue();
        }
        finally
        {
            Delete(root);
        }
    }

    [Test]
    public async Task DeepLink_MayNameAProviderAlone()
    {
        var link = V2pnDeepLink.Parse("v2pn://add?partner=kontur&name=%D0%9A%D0%BE%D0%BD%D1%82%D1%83%D1%80")!;
        await link.HasSubscription.Should().BeFalse();
        await link.Partner.Should().BeEqualTo("kontur");
        await link.Name.Should().BeEqualTo("Контур");
        await V2pnDeepLink.Parse("v2pn://add?url=https%3A%2F%2Fsub.kontur.example%2Fs&partner=kontur")!.HasSubscription.Should().BeTrue();
        foreach (var text in new[] { "v2pn://add", "v2pn://add?partner=..%2Fx", "v2pn://add?url=javascript%3Aalert(1)&partner=kontur", "v2pn://tab?partner=kontur" })
        {
            await (V2pnDeepLink.Parse(text) == null).Should().BeTrue();
        }
        // A preset file adds subscriptions without asking: a tab is never put that way.
        await V2pnPreset.Parse("v2pn://add?partner=kontur").Count.Should().BeEqualTo(0);
    }
}
