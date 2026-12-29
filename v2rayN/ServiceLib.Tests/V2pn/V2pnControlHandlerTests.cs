namespace ServiceLib.Tests.V2pn;

/// <summary>The setting's levels, the log, the toasts, and a change put back when it is not confirmed in time.</summary>
public class V2pnControlHandlerTests
{
    internal sealed class FakeApp : IV2pnControlApp
    {
        public EV2pnControlLevel Level { get; set; } = EV2pnControlLevel.Control;
        public V2pnControlState State { get; set; } = new(Connected: true, Tun: false, Server: "s1", Route: "v2pn-all");
        public List<V2pnControlState> Restored { get; } = [];
        public List<(EV2pnControlNotice Notice, string Source, string? Detail)> Notices { get; } = [];
        public int Checks;
        public int Shown;
        public V2pnControlResult? Next;

        /// <summary>The core will not start with the next change: V2pn switches itself off, as the real one does, after the change returned.</summary>
        public bool CoreFails;

        public Task<JsonObject> StatusAsync()
        {
            if (CoreFails && State.Connected)
            {
                CoreFails = false;
                State = State with { Connected = false, Failed = true };
            }
            var status = new JsonObject
            {
                ["connected"] = State.Connected,
                ["verdict"] = State.Failed ? "core-failed" : State.Connected ? "proxy-connected" : "off",
                ["mode"] = State.Tun ? "vpn" : "proxy",
                ["route"] = V2pnControlData.RouteName(State.Route),
                ["settled"] = true,
            };
            if (State.Failed)
            {
                status["failureReason"] = "server-key";
            }
            return Task.FromResult(status);
        }

        public Task<JsonArray> ServersAsync(string? country) => Task.FromResult(new JsonArray(new JsonObject { ["id"] = "s1", ["country"] = country }));

        public Task<JsonArray> SubsAsync() => Task.FromResult(new JsonArray());

        public Task<string> DiagnosticsAsync() => Task.FromResult("V2pn diagnostics");

        public Task<bool> CheckAsync()
        {
            Checks++;
            return Task.FromResult(State.Connected);
        }

        public Task ShowWindowAsync()
        {
            Shown++;
            return Task.CompletedTask;
        }

        private Task<V2pnControlResult> Change(V2pnControlState after, string message, string? detail = null)
        {
            if (Next is { } next)
            {
                Next = null;
                return Task.FromResult(next);
            }
            if (after == State)
            {
                return Task.FromResult(V2pnControlResult.Already("Already."));
            }
            State = after;
            return Task.FromResult(V2pnControlResult.Done(message, detail));
        }

        /// <summary>The words the last change was asked to answer in.</summary>
        public V2pnControlText? AskedIn;

        public Task<V2pnControlResult> ConnectAsync(V2pnControlText t)
        {
            AskedIn = t;
            return Change(State with { Connected = true }, V2pnControlMessages.Connecting(t));
        }

        public bool KillSwitchEnabled;

        public Task<V2pnControlResult> DisconnectAsync(bool confirmed, V2pnControlText t)
        {
            AskedIn = t;
            if (V2pnControlApp.DisconnectRefusal(confirmed, KillSwitchEnabled, t) is { } refusal)
            {
                return Task.FromResult(refusal);
            }
            return Change(State with { Connected = false }, V2pnControlMessages.Disconnected(t));
        }

        public Task<V2pnControlResult> UseAsync(string? server, bool fastest, string? country, V2pnControlText t)
        {
            AskedIn = t;
            return Change(State with { Server = fastest ? "fastest" : server }, "Switched.", server);
        }

        public Task<V2pnControlResult> SetModeAsync(bool tun, V2pnControlText t)
        {
            AskedIn = t;
            return Change(State with { Tun = tun }, "Mode.", tun ? "vpn" : "proxy");
        }

        public Task<V2pnControlResult> SetRouteAsync(EV2pnPreset preset, V2pnControlText t)
        {
            AskedIn = t;
            return Change(State with { Route = V2pnControlData.RouteId(preset) }, "Route.", V2pnControlData.RouteName(V2pnControlData.RouteId(preset)));
        }

        public Task? CaptureBarrier { get; set; }

        public async Task<V2pnControlState> CaptureAsync()
        {
            if (CaptureBarrier is { } barrier) await barrier;
            return State;
        }

        public Task RestoreAsync(V2pnControlState state)
        {
            Restored.Add(state);
            State = state;
            return Task.CompletedTask;
        }

        public void Announce(EV2pnControlNotice notice, string source, string? detail) => Notices.Add((notice, source, detail));
    }

    internal sealed class Clock
    {
        public DateTime Now { get; set; } = new(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);

        public void Advance(int seconds) => Now = Now.AddSeconds(seconds);
    }

    private static (V2pnControlHandler Handler, FakeApp App, Clock Clock, List<string> Log) Make(EV2pnControlLevel level = EV2pnControlLevel.Control)
    {
        var app = new FakeApp { Level = level };
        var clock = new Clock();
        var log = new List<string>();
        return (new V2pnControlHandler(app, () => clock.Now, log.Add), app, clock, log);
    }

    private static Task<V2pnControlAnswer> Send(V2pnControlHandler handler, string command, JsonObject? args = null, string source = "cli",
        string? lang = null) =>
        handler.HandleAsync(new V2pnControlRequest(1, command, args ?? new JsonObject(), source, lang));

    private static string? Message(V2pnControlAnswer answer) => answer.Ok ? V2pnControlJson.String(answer.Data?["message"]) : answer.ErrorMessage;

    [Test]
    public async Task ARussianRequest_GetsRussianWords_AndOneWithoutLanguageEnglish()
    {
        var (off, _, _, _) = Make(EV2pnControlLevel.Off);
        var (readOnly, _, _, _) = Make(EV2pnControlLevel.ReadOnly);

        await Message(await Send(off, "status", lang: "ru"))!.Should().Contain("Настройки → Общие → «Управление из командной строки и ИИ»");
        await Message(await Send(off, "status"))!.Should().Contain("Settings > General");
        await Message(await Send(readOnly, "disconnect", lang: "ru"))!.Should().Contain("выберите «Управление»");
        await Message(await Send(readOnly, "disconnect"))!.Should().Contain("choose Control");

        var (handler, app, _, _) = Make();
        await Message(await Send(handler, "open", lang: "ru")).Should().BeEqualTo("Окно V2pn открыто.");
        await Message(await Send(handler, "open")).Should().BeEqualTo("V2pn's window is shown.");
        await Message(await Send(handler, "mode", new JsonObject { ["mode"] = "warp" }, lang: "ru")).Should().BeEqualTo("mode — это proxy или vpn.");
        await Message(await Send(handler, "sub-add", lang: "ru")).Should().BeEqualTo("V2pn не знает команду sub-add.");
        await Message(await Send(handler, "confirm", lang: "ru")).Should().BeEqualTo("Подтверждать нечего.");
        app.State = app.State with { Connected = false };
        await Message(await Send(handler, "check", lang: "ru")).Should().BeEqualTo("V2pn не подключён, проверять нечего.");
        await Message(await Send(handler, "check")).Should().BeEqualTo("V2pn is not connected, so there is nothing to check.");
    }

    [Test]
    public async Task AChange_AnswersInTheAskersLanguage_WithTheNoteToConfirm()
    {
        var (handler, app, _, _) = Make();

        var ru = await Send(handler, "disconnect", new JsonObject { ["confirmWithin"] = 30 }, lang: "ru");
        await app.AskedIn.Should().BeEqualTo(V2pnControlText.Russian);
        await Message(ru).Should().BeEqualTo("Отключено. Чтобы оставить изменение, выполните v2pnctl confirm в течение 30 сек, иначе V2pn вернёт как было.");
        await Message(await Send(handler, "confirm", lang: "ru")).Should().BeEqualTo("Изменение оставлено: V2pn не будет его возвращать.");

        var en = await Send(handler, "connect", new JsonObject { ["confirmWithin"] = 30 });
        await app.AskedIn.Should().BeEqualTo(V2pnControlText.English);
        await Message(en).Should().BeEqualTo("Connecting. Run \"v2pnctl confirm\" within 30 s to keep it; otherwise V2pn puts back what was there before.");

        // MCP sends no language: English, with its own way to confirm.
        var mcp = await Send(handler, "disconnect", new JsonObject { ["confirmWithin"] = 60 }, "mcp");
        await app.AskedIn.Should().BeEqualTo(V2pnControlText.English);
        await Message(mcp)!.Should().Contain("Call v2pn_confirm within 60 s");
        // The keys and codes are the same whatever the language.
        await V2pnControlJson.Long(ru.Data?["confirmWithin"]).Should().BeEqualTo(30L);
        await (ru.Data?["status"] is JsonObject).Should().BeTrue();
    }

    [Test]
    public async Task AFailedChange_KeepsItsCodeInRussianToo()
    {
        var (handler, app, _, _) = Make();
        app.Next = V2pnControlResult.Fail(V2pnControlProtocol.ErrNoServer, V2pnControlMessages.NoServer(V2pnControlText.Russian));
        app.State = app.State with { Connected = false };

        var answer = await Send(handler, "connect", lang: "ru");

        await answer.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrNoServer);
        await answer.ErrorMessage.Should().BeEqualTo("Сервер не выбран. Выберите его: v2pnctl use <название>.");
    }

    [Test]
    public async Task Off_AnswersEveryCommandWithHowToTurnItOn()
    {
        var (handler, app, _, _) = Make(EV2pnControlLevel.Off);

        foreach (var command in new[] { "status", "servers", "connect", "disconnect", "confirm" })
        {
            var answer = await Send(handler, command);
            await answer.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrDisabled);
            await answer.ErrorMessage!.Should().Contain("Settings > General");
            await V2pnControlProtocol.ExitCode(answer).Should().BeEqualTo(4);
        }
        await app.State.Connected.Should().BeTrue();
    }

    [Test]
    public async Task ReadOnly_ReadsButChangesNothing()
    {
        var (handler, app, _, _) = Make(EV2pnControlLevel.ReadOnly);

        var status = await Send(handler, "status");
        var servers = await Send(handler, "servers", new JsonObject { ["country"] = "de" });
        var check = await Send(handler, "check");
        var disconnect = await Send(handler, "disconnect");
        var confirm = await Send(handler, "confirm");

        await status.Ok.Should().BeTrue();
        await V2pnControlJson.String(servers.Data?[0]?["country"]).Should().BeEqualTo("DE");
        await check.Ok.Should().BeTrue();
        await app.Checks.Should().BeEqualTo(1);
        await disconnect.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrForbidden);
        await confirm.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrForbidden);
        await app.State.Connected.Should().BeTrue();
    }

    [Test]
    public async Task EveryCommandIsLoggedWithItsSource_AndAChangeIsAnnounced()
    {
        var (handler, app, _, log) = Make();

        await Send(handler, "disconnect", source: "mcp");
        await Send(handler, "status", new JsonObject { ["private"] = new string('x', 16_384) });

        await log.Any(l => l.Contains("mcp disconnect") && l.Contains("done")).Should().BeTrue();
        await log.Any(l => l.Contains("cli status")).Should().BeTrue();
        await log.Any(l => l.Contains("private") || l.Length > 120).Should().BeFalse();
        await app.Notices.Count.Should().BeEqualTo(1);
        await app.Notices[0].Notice.Should().BeEqualTo(EV2pnControlNotice.Disconnected);
        await app.Notices[0].Source.Should().BeEqualTo("mcp");
    }

    [Test]
    public async Task CliDisconnectWithTheKillSwitch_RequiresExplicitConfirmation()
    {
        var (handler, app, _, _) = Make();
        app.KillSwitchEnabled = true;

        var bare = V2pnControlCli.Parse(["disconnect"], out var bareError);
        var denied = await Send(handler, bare.Command, bare.Args);
        await bareError.Should().BeNull();
        await denied.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrNeedsConfirmation);
        await denied.ErrorMessage.Should().Contain("v2pnctl disconnect --confirm");
        await app.State.Connected.Should().BeTrue();

        var confirmed = V2pnControlCli.Parse(["disconnect", "--confirm"], out var confirmError);
        var accepted = await Send(handler, confirmed.Command, confirmed.Args);
        await confirmError.Should().BeNull();
        await accepted.Ok.Should().BeTrue();
        await app.State.Connected.Should().BeFalse();
    }

    [Test]
    public async Task AnOrdinaryChangeClearsThePendingRevert()
    {
        var (handler, app, clock, _) = Make();
        await Send(handler, "disconnect", new JsonObject { ["confirmWithin"] = 30 });
        await handler.Waiting.Should().BeTrue();

        var answer = await Send(handler, "mode", new JsonObject { ["mode"] = "vpn" });
        await answer.Ok.Should().BeTrue();
        await handler.Waiting.Should().BeFalse();
        clock.Advance(31);
        await handler.TickAsync();
        await app.Restored.Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task NothingChanged_NothingIsAnnounced_AndNothingWaits()
    {
        var (handler, app, _, _) = Make();

        var answer = await Send(handler, "connect", new JsonObject { ["confirmWithin"] = 30 });

        await answer.Ok.Should().BeTrue();
        await app.Notices.Count.Should().BeEqualTo(0);
        await handler.Waiting.Should().BeFalse();
        await (answer.Data?["confirmWithin"] == null).Should().BeTrue();
        await V2pnControlJson.String(answer.Data?["message"])!.Should().NotContain("confirm");
    }

    [Test]
    public async Task TheHintToConfirm_NamesWhatTheAskerCalls()
    {
        var (handler, app, _, _) = Make();

        var cli = await Send(handler, "disconnect", new JsonObject { ["confirmWithin"] = 30 });
        var mcp = await Send(handler, "connect", new JsonObject { ["confirmWithin"] = 30 }, "mcp");

        await V2pnControlJson.String(cli.Data?["message"])!.Should().Contain("v2pnctl confirm");
        await V2pnControlJson.String(mcp.Data?["message"])!.Should().Contain("v2pn_confirm");
        await app.State.Connected.Should().BeTrue();
    }

    [Test]
    public async Task AFailedChangeKeepsItsCode()
    {
        var (handler, app, _, _) = Make();
        app.State = app.State with { Connected = false };
        app.Next = V2pnControlResult.Fail(V2pnControlProtocol.ErrNeedsConfirmation, "VPN mode needs administrator rights.");

        var answer = await Send(handler, "connect", new JsonObject { ["confirmWithin"] = 30 });

        await answer.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrNeedsConfirmation);
        await V2pnControlProtocol.ExitCode(answer).Should().BeEqualTo(2);
        await handler.Waiting.Should().BeFalse();
    }

    [Test]
    public async Task AnUnconfirmedChange_IsPutBackWhenItsTimeRunsOut()
    {
        var (handler, app, clock, _) = Make();
        var before = app.State;

        var answer = await Send(handler, "disconnect", new JsonObject { ["confirmWithin"] = 20 }, "mcp");
        await answer.Ok.Should().BeTrue();
        await V2pnControlJson.Long(answer.Data?["confirmWithin"]).Should().BeEqualTo(20L);
        await V2pnControlJson.Long(answer.Data?["status"]?["pendingConfirm"]?["secondsLeft"]).Should().BeEqualTo(20L);

        clock.Advance(19);
        await handler.TickAsync();
        await app.Restored.Count.Should().BeEqualTo(0);
        await app.State.Connected.Should().BeFalse();

        clock.Advance(2);
        await handler.TickAsync();
        await app.Restored.Count.Should().BeEqualTo(1);
        await app.State.Should().BeEqualTo(before);
        await app.Notices[^1].Notice.Should().BeEqualTo(EV2pnControlNotice.Reverted);
        await handler.Waiting.Should().BeFalse();
    }

    [Test]
    public async Task AConfirmedChange_Stays()
    {
        var (handler, app, clock, _) = Make();

        await Send(handler, "use", new JsonObject { ["server"] = "s2", ["confirmWithin"] = 10 });
        var confirm = await Send(handler, "confirm");
        clock.Advance(60);
        await handler.TickAsync();

        await V2pnControlJson.Bool(confirm.Data?["confirmed"]).Should().BeEqualTo(true);
        await app.Restored.Count.Should().BeEqualTo(0);
        await app.State.Server.Should().BeEqualTo("s2");
    }

    [Test]
    public async Task ConfirmWithNothingWaiting_SaysSo()
    {
        var (handler, _, _, _) = Make();

        var answer = await Send(handler, "confirm");

        await answer.Ok.Should().BeTrue();
        await V2pnControlJson.Bool(answer.Data?["confirmed"]).Should().BeEqualTo(false);
    }

    [Test]
    public async Task ChangesWaitingTogether_GoBackToBeforeTheFirst()
    {
        var (handler, app, clock, _) = Make();
        var before = app.State;

        await Send(handler, "route", new JsonObject { ["route"] = "ru-direct", ["confirmWithin"] = 30 });
        clock.Advance(20);
        await Send(handler, "mode", new JsonObject { ["mode"] = "vpn", ["confirmWithin"] = 30 });
        clock.Advance(20);
        await handler.TickAsync();
        await app.Restored.Count.Should().BeEqualTo(0);

        clock.Advance(11);
        await handler.TickAsync();

        await app.Restored.Count.Should().BeEqualTo(1);
        await app.State.Should().BeEqualTo(before);
    }

    [Test]
    public async Task AChangeMadeSince_IsLeftAlone()
    {
        var (handler, app, clock, log) = Make();

        await Send(handler, "disconnect", new JsonObject { ["confirmWithin"] = 15 });
        // The person connects again in the window, to another server.
        app.State = app.State with { Connected = true, Server = "s9" };
        clock.Advance(16);
        await handler.TickAsync();

        await app.Restored.Count.Should().BeEqualTo(0);
        await app.State.Server.Should().BeEqualTo("s9");
        await log.Any(l => l.Contains("left as it is")).Should().BeTrue();
    }

    [Test]
    public async Task ASwitchTheCoreCannotStartWith_IsStillPutBack()
    {
        var (handler, app, clock, _) = Make();
        var before = app.State;
        app.CoreFails = true;

        await Send(handler, "use", new JsonObject { ["server"] = "broken", ["confirmWithin"] = 20 }, "mcp");
        await app.State.Connected.Should().BeFalse();
        clock.Advance(21);
        await handler.TickAsync();

        await app.Restored.Count.Should().BeEqualTo(1);
        await app.State.Should().BeEqualTo(before);
        await app.Notices[^1].Notice.Should().BeEqualTo(EV2pnControlNotice.Reverted);
    }

    [Test]
    public async Task ThePersonsDisconnectAfterAFailure_IsLeftAlone()
    {
        var (handler, app, clock, log) = Make();

        await Send(handler, "use", new JsonObject { ["server"] = "s2", ["confirmWithin"] = 20 });
        // The core fell, the kill switch held, and the person pressed Disconnect: their word, not V2pn's.
        app.State = app.State with { Connected = false, Failed = true, Requests = app.State.Requests + 1 };
        clock.Advance(21);
        await handler.TickAsync();

        await app.Restored.Count.Should().BeEqualTo(0);
        await log.Any(l => l.Contains("left as it is")).Should().BeTrue();
    }

    [Test]
    public async Task OnlyAFailureExcusesAConnectionThatWentOff()
    {
        var before = new V2pnControlState(Connected: true, Tun: true, Server: "s1", Route: "v2pn-all", Requests: 4);
        var off = before with { Connected = false, Tun = false };

        await off.ChangedBySomeoneSince(before).Should().BeTrue();
        await (off with { Failed = true }).ChangedBySomeoneSince(before).Should().BeFalse();
        await (off with { Failed = true, Server = "s2" }).ChangedBySomeoneSince(before).Should().BeTrue();
        await (off with { Failed = true, Route = "v2pn-ru-direct" }).ChangedBySomeoneSince(before).Should().BeTrue();
        await (before with { Requests = 5 }).ChangedBySomeoneSince(before).Should().BeTrue();
        await before.ChangedBySomeoneSince(before).Should().BeFalse();
    }

    [Test]
    public async Task AChangeTheCoreCannotStartWith_AnswersAsAFailure()
    {
        var (handler, app, _, _) = Make();
        app.CoreFails = true;

        var answer = await Send(handler, "use", new JsonObject { ["server"] = "broken", ["confirmWithin"] = 20 });

        await answer.Ok.Should().BeFalse();
        await answer.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrCoreFailed);
        await V2pnControlProtocol.ExitCode(answer).Should().BeEqualTo(V2pnControlProtocol.ExitError);
        await answer.ErrorMessage!.Should().Contain("the core did not start (the server's REALITY key is not valid)");
        await answer.ErrorMessage!.Should().Contain("puts back what was there before");
        await handler.Waiting.Should().BeTrue();
    }

    [Test]
    public async Task AnOldFailure_DoesNotFailAChangeThatStartsNothing()
    {
        var (handler, app, _, _) = Make();
        app.State = app.State with { Connected = false, Failed = true };

        var answer = await Send(handler, "use", new JsonObject { ["server"] = "s2" });

        await answer.Ok.Should().BeTrue();
    }

    [Test]
    public async Task ConnectionRequests_CountEveryConnectDisconnectAndMode()
    {
        var service = new V2pnConnectionService();
        var before = service.Requests;

        await service.ConnectAsync();
        service.Disconnect();
        await service.SetModeAsync(true);

        await (service.Requests - before).Should().BeEqualTo(3L);
    }

    [Test]
    public async Task WhileACommandWaits_V2pnDoesNotSwitchServersItself()
    {
        var config = new Config { UiItem = new UIItem() };

        await V2pnAutoSwitch.MayAct(config, commandWaiting: false).Should().BeTrue();
        await V2pnAutoSwitch.MayAct(config, commandWaiting: true).Should().BeFalse();
        config.UiItem.V2pnAutoSwitch = false;
        await V2pnAutoSwitch.MayAct(config, commandWaiting: false).Should().BeFalse();
    }

    [Test]
    public async Task ConfirmWithin_IsChecked()
    {
        var (handler, _, _, _) = Make();

        var tooShort = await Send(handler, "disconnect", new JsonObject { ["confirmWithin"] = 1 });
        var notANumber = await Send(handler, "disconnect", new JsonObject { ["confirmWithin"] = "soon" });
        var onARead = await Send(handler, "status", new JsonObject { ["confirmWithin"] = 30 });

        await tooShort.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrBadRequest);
        await notANumber.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrBadRequest);
        await onARead.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrBadRequest);
    }

    [Test]
    public async Task WrongArguments_AndUnknownCommands_AreRefused()
    {
        var (handler, _, _, _) = Make();

        await (await Send(handler, "route", new JsonObject { ["route"] = "moon" })).ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrBadRequest);
        await (await Send(handler, "mode", new JsonObject { ["mode"] = "tunnel" })).ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrBadRequest);
        await (await Send(handler, "use")).ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrBadRequest);
        await (await Send(handler, "sub-add")).ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrUnknownCommand);
    }

    [Test]
    public async Task ABrokenLine_GetsAnAnswerToo()
    {
        var (handler, _, _, _) = Make();

        var answer = V2pnControlAnswer.Parse(await handler.HandleLineAsync("{not json"), 0);

        await answer.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrBadRequest);
    }

    [Test]
    public async Task ReadsAnswerWithWhatTheAppSays()
    {
        var (handler, app, _, _) = Make();

        var diag = await Send(handler, "diag");
        var open = await Send(handler, "open");
        app.State = app.State with { Connected = false };
        var check = await Send(handler, "check");

        await V2pnControlJson.String(diag.Data?["text"]).Should().BeEqualTo("V2pn diagnostics");
        await app.Shown.Should().BeEqualTo(1);
        await open.Ok.Should().BeTrue();
        await check.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrNotConnected);
    }
}
