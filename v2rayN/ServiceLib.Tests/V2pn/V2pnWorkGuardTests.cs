namespace ServiceLib.Tests.V2pn;

public class V2pnWorkGuardTests
{
    // No application singleton, history, network or real time in these tests.
    private readonly V2pnControlHandlerTests.Clock _clock = new();
    private readonly V2pnControlHandlerTests.FakeApp _app = new();
    private readonly V2pnControlHandler _handler;
    private V2pnWorkGuardState Guard => _handler.Guard;

    public V2pnWorkGuardTests()
    {
        _handler = new V2pnControlHandler(_app, () => _clock.Now, _ => { })
        {
            Guard = new V2pnWorkGuardState(() => _clock.Now),
        };
    }

    private Task<V2pnControlAnswer> Send(string command, JsonObject? args = null, string? lang = null) =>
        _handler.HandleAsync(new V2pnControlRequest(1, command, args ?? new JsonObject(), "mcp", lang));

    private Task<V2pnControlAnswer> Protect(int minutes) => Send("protect", new JsonObject { ["minutes"] = minutes });

    [Test]
    public async Task LeasesOnlyExtendProtection_TheOwnerCanEndIt()
    {
        Guard.Set(DateTimeOffset.MaxValue);
        await (await Protect(30)).Ok.Should().BeTrue();
        await Guard.Until.Should().BeEqualTo(DateTimeOffset.MaxValue);
        Guard.Set(default);
        await Guard.Active.Should().BeFalse();
        await (await Protect(60)).Ok.Should().BeTrue();
        var end = Guard.Until;
        _clock.Advance(10);
        await (await Protect(1)).Ok.Should().BeTrue();
        await Guard.Until.Should().BeEqualTo(end);
        _clock.Advance(3590);
        await Guard.Active.Should().BeFalse();
        await (await Send("disconnect")).Ok.Should().BeTrue();
    }

    [Test]
    public async Task ALeaseBlocksChangesButAllowsStatusAndChecks()
    {
        await (await Protect(15)).Ok.Should().BeTrue();
        foreach (var command in V2pnControlProtocol.RevertibleCommands)
        {
            var answer = await Send(command, lang: "ru");
            await answer.ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrForbidden);
            await answer.ErrorMessage.Should().BeEqualTo(V2pnWorkGuard.WarningRu);
        }
        await _app.Notices.Count.Should().BeEqualTo(0);
        await (await Send("check")).Ok.Should().BeTrue();
        var status = await Send("status");
        await V2pnControlJson.String(status.Data?["protectedUntil"]).Should().BeEqualTo(Guard.Until.ToString("O"));
    }

    [Test]
    public async Task InvalidOrReadOnlyRequestsNeverCreateProtection()
    {
        foreach (var minutes in new[] { -1, 0, 61 })
            await (await Protect(minutes)).ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrBadRequest);
        _app.Level = EV2pnControlLevel.ReadOnly;
        await (await Protect(15)).ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrForbidden);
        await Guard.Active.Should().BeFalse();
    }

    [Test]
    public async Task ALeaseWaitsForAnInFlightChangeAndCannotMaskItsRollback()
    {
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _app.CaptureBarrier = barrier.Task;
        var change = Send("disconnect", new JsonObject { ["confirmWithin"] = 30 });
        var protection = Protect(5);
        var waited = !protection.IsCompleted;
        barrier.SetResult();
        await waited.Should().BeTrue();
        await (await change).Ok.Should().BeTrue();
        await (await protection).ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrBadRequest);
        await Guard.Active.Should().BeFalse();
        _clock.Advance(31);
        await _handler.TickAsync();
        await _app.State.Connected.Should().BeTrue();
        await (await Protect(5)).Ok.Should().BeTrue();
    }

    [Test]
    public async Task AManualHoldStartedDuringSnapshotPreventsTheChange()
    {
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _app.CaptureBarrier = barrier.Task;
        var change = Send("disconnect", new JsonObject { ["confirmWithin"] = 30 });
        Guard.Set(DateTimeOffset.MaxValue);
        barrier.SetResult();
        await (await change).ErrorCode.Should().BeEqualTo(V2pnControlProtocol.ErrForbidden);
        await _app.State.Connected.Should().BeTrue();
        await _handler.Waiting.Should().BeFalse();
    }
}
