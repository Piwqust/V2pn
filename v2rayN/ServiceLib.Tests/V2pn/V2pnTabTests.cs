namespace ServiceLib.Tests.V2pn;

public class V2pnTabTests
{
    private static readonly string[] Domains = ["sub.kontur.example"];

    private const string Small = """
        {
          "v": 1, "nav": "left",
          "look": { "colors": { "bg": "#E6E9EC", "card": "#FFFFFF", "ink": "#12161A", "accent": "#2F4DFF", "extra": "#C9D3FF" },
                    "text": "Geist", "head": "Inter", "radius": 12, "gap": 10 },
          "words": { "off": "Отключено", "wait": "Подключаемся", "on": "Подключено", "go": "Подключиться", "cancel": "Отменить", "stop": "Отключиться" },
          "links": { "pay": "https://kontur.example/pay", "reserve": "https://t.me/kontur_bot", "mail": "help@kontur.example" },
          "pages": [
            { "id": "home", "name": "Обзор", "icon": "home", "blocks": [
              { "id": "a", "kind": "connect", "look": "panel", "tone": "ink", "w": 4, "h": 5 },
              { "id": "b", "kind": "tariffs", "title": "Тарифы", "items": "Месяц | 390 ₽ | 5 устройств\n\nГод | 3 490 ₽", "w": 8, "h": 5 }
            ] }
          ]
        }
        """;

    private static V2pnTab? Read(string json, out string problem, params string[] pictures) =>
        V2pnTabReader.Parse(JsonNode.Parse(json), Domains, pictures.Contains, out problem);

    /// <summary>The small tab with one thing changed.</summary>
    private static V2pnTab? With(Action<JsonObject> change, out string problem)
    {
        var root = (JsonObject)JsonNode.Parse(Small)!;
        change(root);
        return V2pnTabReader.Parse(root, Domains, _ => false, out problem);
    }

    private static JsonObject Block(JsonObject root, int i = 0) => (JsonObject)root["pages"]![0]!["blocks"]![i]!;

    [Test]
    public async Task Tab_WithKnownThings_IsRead()
    {
        var tab = Read(Small, out var problem)!;

        await problem.Should().BeEqualTo(string.Empty);
        await tab.Nav.Should().BeEqualTo("left");
        await tab.Look.Colors.Accent.Should().BeEqualTo("#2F4DFF");
        await tab.Words.Go.Should().BeEqualTo("Подключиться");
        await tab.Links.Pay.Should().BeEqualTo("https://kontur.example/pay");
        await tab.Pages[0].Blocks[0].Tone.Should().BeEqualTo(V2pnTabTones.Ink);
        // Rows of words: an empty line is nobody's tariff, a missing cell is just not there.
        var rows = tab.Pages[0].Blocks[1].Items;
        await rows.Count.Should().BeEqualTo(2);
        await rows[0][2].Should().BeEqualTo("5 устройств");
        await rows[1].Count.Should().BeEqualTo(2);
        await tab.NeedsNewer.Should().BeFalse();
        await tab.Has(V2pnTabKinds.Connect).Should().BeTrue();
        await tab.Has(V2pnTabKinds.Map).Should().BeFalse();
    }

    [Test]
    public async Task Tab_AnythingOffTheLists_RefusesTheWholeTab_AndSaysWhere()
    {
        var cases = new (string Where, Action<JsonObject> Change)[]
        {
            ("onclick", r => Block(r)["onclick"] = "alert(1)"),
            (".kind", r => Block(r)["kind"] = "html"),
            (".look", r => Block(r)["look"] = "url(x)"),
            (".tone", r => Block(r)["tone"] = "#fff"),
            (".tap", r => Block(r)["tap"] = "javascript:alert(1)"),
            (".src", r => Block(r)["src"] = "https://x.example/y.png"),
            (".w", r => Block(r)["w"] = 13),
            (".h", r => Block(r)["h"] = 2.5),
            (".id", r => Block(r, 1)["id"] = "a"),
            ("colors.bg", r => r["look"]!["colors"]!["bg"] = "red"),
            ("look.head", r => r["look"]!["head"] = "Comic Sans"),
            ("look.radius", r => r["look"]!["radius"] = 400),
            ("words.go", r => r["words"]!["go"] = " "),
            ("words.stop", r => r["words"]!["stop"] = new string('я', 25)),
            ("tab.nav", r => r["nav"] = "right"),
            ("script", r => r["script"] = "x"),
            ("pages", r => r["pages"] = new JsonArray()),
            (".name", r => r["pages"]![0]!["name"] = "a\u202Eb"),
            (".title", r => Block(r)["title"] = "a\u0007b"),
        };
        foreach (var (where, change) in cases)
        {
            var tab = With(change, out var problem);
            await (tab == null).Should().BeTrue();
            await problem.Contains(where).Should().BeTrue();
        }
    }

    [Test]
    public async Task Links_StayOnTheProvidersSiteOrTelegram()
    {
        foreach (var good in new[] { "https://kontur.example/x", "https://pay.kontur.example/x", "https://t.me/kontur_bot" })
        {
            await (With(r => r["links"]!["pay"] = good, out _) != null).Should().BeTrue();
        }
        foreach (var bad in new[]
        {
            "http://kontur.example/", "javascript:alert(1)", "https://other.example/pay", "https://kontur.example@evil.example/",
            "https://kontur.example.evil.example/", "file:///c:/windows/system32/calc.exe", "v2pn://add?url=x", "",
        })
        {
            await (With(r => r["links"]!["pay"] = bad, out var problem) == null).Should().BeTrue();
            await problem.Contains("links.pay").Should().BeTrue();
        }
        foreach (var bad in new[] { "help@evil.example", "help@t.me", "help@kontur.example?cc=x@evil.example", "kontur.example" })
        {
            await (With(r => r["links"]!["mail"] = bad, out _) == null).Should().BeTrue();
        }
    }

    [Test]
    public async Task Drawing_KeepsItsSpaces_AndBelongsToTheSecondFormat()
    {
        static void Add(JsonObject r) => ((JsonArray)r["pages"]![0]!["blocks"]!).Add(new JsonObject
        {
            ["id"] = "d", ["kind"] = "ascii", ["w"] = 4, ["h"] = 3, ["art"] = "  /\\  \r\n /##\\", ["lit"] = "\n  11",
        });
        var tab = With(r => { r["v"] = 2; Add(r); }, out var problem)!;
        var block = tab.Pages[0].Blocks[^1];

        await problem.Should().BeEqualTo(string.Empty);
        await tab.NeedsNewer.Should().BeFalse();
        await string.Join('|', block.Art).Should().BeEqualTo("  /\\| /##\\");
        await string.Join('|', block.Lit).Should().BeEqualTo("|  11");
        await block.Look!.Should().BeEqualTo("state");
        // An older V2pn refuses a tab of the first format that has it, so the tab has to say what it is.
        await (With(Add, out problem) == null).Should().BeTrue();
        await problem.Contains("tab.v has to be 2").Should().BeTrue();
    }

    [Test]
    public async Task Tab_OfANewerFormat_KeepsWorking_WithoutWhatIsNew()
    {
        var tab = With(r =>
        {
            r["v"] = 3;
            r["sound"] = "bells";
            ((JsonArray)r["pages"]![0]!["blocks"]!).Add(new JsonObject { ["id"] = "c", ["kind"] = "hologram", ["w"] = 4, ["h"] = 2 });
            ((JsonArray)r["pages"]!).Add(new JsonObject
            {
                ["id"] = "new", ["name"] = "Новое", ["icon"] = "saturn",
                ["blocks"] = new JsonArray(new JsonObject { ["id"] = "a", ["kind"] = "hologram", ["w"] = 12, ["h"] = 8 }),
            });
        }, out var problem)!;

        await problem.Should().BeEqualTo(string.Empty);
        await tab.NeedsNewer.Should().BeTrue();
        await tab.Pages.Count.Should().BeEqualTo(1);
        await tab.Pages[0].Blocks.Count.Should().BeEqualTo(2);
        // A newer format is no way round the rules that keep people safe.
        await (With(r => { r["v"] = 3; r["links"]!["pay"] = "https://evil.example/"; }, out _) == null).Should().BeTrue();
        await (With(r => { r["v"] = 3; Block(r)["src"] = "https://evil.example/x.png"; }, out _) == null).Should().BeTrue();
    }

    [Test]
    public async Task Pack_CarriesTheTab_OnlyWithTheEditionGrant_AndABrokenOneLeavesThePack()
    {
        static V2pnPartnerPack Pack(Action<JsonObject> more, params string[] grants)
        {
            var listing = TestPartner.Listing(domains: ["sub.kontur.example"], grants: grants);
            return V2pnPartnerTrust.ReadPack(TestPartner.Pack(more: more), listing, out _)!;
        }
        var good = Pack(p => p["tab"] = JsonNode.Parse(Small), "edition");
        var without = Pack(p => p["tab"] = JsonNode.Parse(Small), "account");
        var broken = Pack(p => { p["tab"] = JsonNode.Parse(Small); p["tab"]!["nav"] = "right"; }, "edition");

        await (good.Tab != null).Should().BeTrue();
        await (without.Tab == null).Should().BeTrue();
        await (broken.Tab == null).Should().BeTrue();
        await broken.Name.Should().BeEqualTo("Configra");
        await broken.Notes.Any(n => n.Contains("tab.nav")).Should().BeTrue();
    }

    // ---- what V2pn says and offers ----

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private static SubInfoItem Info(double days = 19, long total = 100, long used = 24, EV2pnSubUpdateResult last = EV2pnSubUpdateResult.Ok, int failed = 0, string? detail = null) => new()
    {
        Id = "1",
        HasUserInfo = true,
        Expire = Now.AddDays(days).ToUnixTimeSeconds(),
        Total = total,
        Download = used,
        LastResult = last,
        FailedInRow = failed,
        LastResultDetail = detail,
    };

    [Test]
    public async Task Sub_IsReadFromWhatThePanelSaid()
    {
        await V2pnTabRules.SubOf(Info(), Now).Should().BeEqualTo(V2pnTabSub.Ok);
        await V2pnTabRules.SubOf(Info(days: -1), Now).Should().BeEqualTo(V2pnTabSub.Over);
        await V2pnTabRules.SubOf(Info(used: 100), Now).Should().BeEqualTo(V2pnTabSub.OutOfTraffic);
        await V2pnTabRules.SubOf(Info(last: EV2pnSubUpdateResult.DeviceLimit, failed: 1), Now).Should().BeEqualTo(V2pnTabSub.DeviceLimit);
        // One bad answer is not the provider's word yet.
        await V2pnTabRules.SubOf(Info(last: EV2pnSubUpdateResult.Empty, failed: 1), Now).Should().BeEqualTo(V2pnTabSub.Ok);
        await V2pnTabRules.SubOf(Info(last: EV2pnSubUpdateResult.Empty, failed: 2), Now).Should().BeEqualTo(V2pnTabSub.Paused);
        await V2pnTabRules.SubOf(Info(last: EV2pnSubUpdateResult.Unreachable, failed: 2, detail: "HTTP 404"), Now).Should().BeEqualTo(V2pnTabSub.Ok);
        await V2pnTabRules.SubOf(Info(last: EV2pnSubUpdateResult.Unreachable, failed: 3, detail: "HTTP 404"), Now).Should().BeEqualTo(V2pnTabSub.LinkGone);
        await V2pnTabRules.SubOf(Info(last: EV2pnSubUpdateResult.Unreachable, failed: 9, detail: "HTTP 502"), Now).Should().BeEqualTo(V2pnTabSub.Ok);
        // A panel that says why wins over an empty list: expired 3x-ui subscriptions answer with nothing.
        await V2pnTabRules.SubOf(Info(days: -1, last: EV2pnSubUpdateResult.Empty, failed: 5), Now).Should().BeEqualTo(V2pnTabSub.Over);
        // Zero is "no limit" and "never ends"; a panel that sent nothing is neither.
        var free = Info(total: 0);
        free.Expire = 0;
        await V2pnTabRules.SubOf(free, Now).Should().BeEqualTo(V2pnTabSub.Ok);
        await (V2pnTabRules.LeftOf(free) == null && V2pnTabRules.DaysOf(free, Now) == null).Should().BeTrue();
    }

    [Test]
    public async Task EveryMixture_NeverLeadsToADeadEnd()
    {
        var bad = new List<string>();
        var n = 0;
        bool[] flags = [false, true];
        foreach (var sub in Enum.GetValues<V2pnTabSub>())
        foreach (var payment in Enum.GetValues<V2pnTabPayment>())
        foreach (var days in new int?[] { null, 0, 3, 19 })
        foreach (var left in new double?[] { null, 0.04, 0.76 })
        foreach (var mask in Enumerable.Range(0, 128))
        {
            bool Bit(int i) => flags[(mask >> i) & 1];
            var s = new V2pnTabState
            {
                Sub = sub, Payment = payment, Days = days, Left = left,
                Online = Bit(0), Connected = Bit(1), Problem = Bit(2), HasPay = Bit(3), HasCabinet = Bit(4), HasSupport = Bit(5), Stale = Bit(6),
            };
            n++;
            var instead = V2pnTabRules.Instead(s);
            var notice = V2pnTabRules.Notice(s);
            V2pnTabDo?[] offered = [instead, notice?.Main, notice?.More];
            var at = s.ToString();
            void Check(bool ok, string why)
            {
                if (!ok)
                {
                    bad.Add($"{why}: {at}");
                }
            }
            Check(!s.Connected || instead == null, "a working connection cannot be switched off");
            Check(s.Connected || sub == V2pnTabSub.Ok || instead is not (null or V2pnTabDo.Connect), "offers a Connect that cannot work");
            Check(sub is V2pnTabSub.Ok or V2pnTabSub.Guest || notice != null, "says nothing");
            Check(payment is not (V2pnTabPayment.Waiting or V2pnTabPayment.Late) || !s.Online || sub == V2pnTabSub.Guest || !offered.Contains(V2pnTabDo.Pay), "offers to pay twice");
            Check(s.HasPay || !offered.Contains(V2pnTabDo.Pay), "a payment page nobody gave");
            Check(s.HasCabinet || !offered.Contains(V2pnTabDo.Cabinet), "a cabinet nobody gave");
            Check(s.HasSupport || !offered.Contains(V2pnTabDo.Support), "a support nobody gave");
            Check(sub is not (V2pnTabSub.Paused or V2pnTabSub.DeviceRefused) || !offered.Contains(V2pnTabDo.Pay), "asks for money that does not help");
            Check(notice?.Main == null || notice.Main != notice.More, "two buttons do the same");
        }

        await n.Should().BeEqualTo(8 * 4 * 4 * 3 * 128);
        await string.Join("\n", bad.Take(5)).Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task Notice_TheMostImportantOneOnly()
    {
        static V2pnTabSays? Says(V2pnTabState s) => V2pnTabRules.Notice(s)?.Says;
        var all = new V2pnTabState
        {
            Online = false, Sub = V2pnTabSub.Over, Payment = V2pnTabPayment.Waiting, Problem = true, Days = 0, Left = 0, Stale = true, NeedsNewer = true, Elsewhere = true, LocalOnly = true, HasPay = true,
        };
        await Says(all).Should().BeEqualTo(V2pnTabSays.Offline);
        await Says(all = all with { Online = true }).Should().BeEqualTo(V2pnTabSays.WaitingForPayment);
        await Says(all = all with { Payment = V2pnTabPayment.None }).Should().BeEqualTo(V2pnTabSays.Over);
        await Says(all = all with { Sub = V2pnTabSub.Ok }).Should().BeEqualTo(V2pnTabSays.Problem);
        await Says(all = all with { Problem = false }).Should().BeEqualTo(V2pnTabSays.EndsSoon);
        await Says(all = all with { Days = 19 }).Should().BeEqualTo(V2pnTabSays.LowTraffic);
        await Says(all = all with { Left = 0.5 }).Should().BeEqualTo(V2pnTabSays.Stale);
        await Says(all = all with { Stale = false }).Should().BeEqualTo(V2pnTabSays.Elsewhere);
        await Says(all = all with { Elsewhere = false }).Should().BeEqualTo(V2pnTabSays.LocalOnly);
        await Says(all = all with { LocalOnly = false }).Should().BeEqualTo(V2pnTabSays.NeedsNewer);
        await (Says(all with { NeedsNewer = false }) == null).Should().BeTrue();
    }

    // ---- waiting for a payment ----

    [Test]
    public async Task Payment_ArrivesWhenTheSubscriptionGrows()
    {
        foreach (var (name, before, after, grew) in new[]
        {
            ("longer term", Info(days: 2), Info(days: 33), true),
            ("more traffic", Info(), Info(total: 300), true),
            ("a new period", Info(used: 100), Info(used: 0), true),
            ("the same", Info(), Info(), false),
            ("only spent", Info(used: 24), Info(used: 30), false),
            ("seconds of drift", Info(days: 2), Info(days: 2.001), false),
        })
        {
            var watch = new V2pnPaymentWatch();
            watch.Opened(before, Now);
            var state = watch.Look(after, Now.AddMinutes(1));
            await $"{name}: {state}".Should().BeEqualTo($"{name}: {(grew ? V2pnTabPayment.Arrived : V2pnTabPayment.Waiting)}");
        }
    }

    [Test]
    public async Task Payment_OpenedAgain_IsStillComparedWithTheStart_AndGetsLate()
    {
        var watch = new V2pnPaymentWatch();
        var before = Info(days: 2);
        watch.Opened(before, Now);
        await watch.Due(Now.AddSeconds(5)).Should().BeFalse();
        await watch.Due(Now.AddSeconds(21)).Should().BeTrue();
        await watch.Due(Now.AddSeconds(22)).Should().BeFalse();

        await watch.Look(before, Now.AddMinutes(11)).Should().BeEqualTo(V2pnTabPayment.Late);
        // The page again: the wait starts over, what it is compared with does not.
        watch.Opened(Info(days: 33), Now.AddMinutes(12));
        await watch.State.Should().BeEqualTo(V2pnTabPayment.Waiting);
        await watch.Look(Info(days: 33), Now.AddMinutes(13)).Should().BeEqualTo(V2pnTabPayment.Arrived);

        // An unanswered panel is no payment, and a day later V2pn lets it be.
        watch.Opened(before, Now);
        await watch.Look(null, Now.AddMinutes(1)).Should().BeEqualTo(V2pnTabPayment.Waiting);
        await watch.Look(before, Now.AddDays(1.1)).Should().BeEqualTo(V2pnTabPayment.None);
        watch.Opened(before, Now);
        watch.Stop();
        await watch.Due(Now.AddHours(1)).Should().BeFalse();

        // Back in V2pn's window, the panel is asked at once, not at the next turn.
        watch.Opened(before, Now);
        await watch.Due(Now.AddSeconds(5)).Should().BeFalse();
        watch.Soon();
        await watch.Due(Now.AddSeconds(5)).Should().BeTrue();
    }

    // ---- what was spent a day ----

    private static readonly DateOnly Day = new(2026, 12, 18);

    [Test]
    public async Task Usage_IsTheGrowthBetweenAnswers()
    {
        // The first answer says where to count from, not what the day spent.
        var log = V2pnTabUsage.Note(null, 500, Day);
        await V2pnTabUsage.Days(log, Day).Count.Should().BeEqualTo(0);
        V2pnTabUsage.Note(log, 530, Day);
        V2pnTabUsage.Note(log, 530, Day.AddDays(1));
        // V2pn was closed for a day: what was spent meanwhile falls on the day it asked again.
        V2pnTabUsage.Note(log, 600, Day.AddDays(3));
        // A smaller total is a new period, all of it spent since.
        V2pnTabUsage.Note(log, 20, Day.AddDays(3));
        var days = V2pnTabUsage.Days(log, Day.AddDays(3));
        await days.Count.Should().BeEqualTo(V2pnTabUsage.Shown);
        await string.Join(" ", days.TakeLast(5).Select(d => d.Bytes)).Should().BeEqualTo("0 30 0 0 90");
        await days[^1].Day.Should().BeEqualTo(Day.AddDays(3));
    }

    [Test]
    public async Task Usage_IsKeptOnDisk_AndABrokenFileIsStartedOver()
    {
        var file = Path.Combine(Path.GetTempPath(), $"v2pn-usage-{Guid.NewGuid():N}.json");
        try
        {
            new V2pnTabUsage(file).Note(Info(used: 10), Day);
            new V2pnTabUsage(file).Note(Info(used: 34), Day.AddDays(1));
            var read = new V2pnTabUsage(file).For("1", Day.AddDays(1));
            await read[^1].Bytes.Should().BeEqualTo(24);
            await new V2pnTabUsage(file).For("another", Day).Count.Should().BeEqualTo(0);

            await File.WriteAllTextAsync(file, "{broken");
            var again = new V2pnTabUsage(file);
            again.Note(Info(used: 50), Day);
            await again.For("1", Day).Count.Should().BeEqualTo(0);
            // A panel that does not tell the traffic gives nothing to count.
            again.Note(new SubInfoItem { Id = "2" }, Day);
            await (await File.ReadAllTextAsync(file)).Contains("\"2\"").Should().BeFalse();
        }
        finally
        {
            File.Delete(file);
        }
    }
}
