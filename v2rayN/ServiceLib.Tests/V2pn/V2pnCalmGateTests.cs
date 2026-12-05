namespace ServiceLib.Tests.V2pn;

public class V2pnCalmGateTests
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);

    // Timers may fire a little early; the margin is far below the pause it checks.
    private static readonly TimeSpan Slack = TimeSpan.FromMilliseconds(40);

    private sealed class Meter
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Lock _lock = new();
        private int _running;

        public int Most { get; private set; }

        public List<(string Name, TimeSpan From, TimeSpan To)> Done { get; } = [];

        public Func<Task<int>> Ping(string name, int milliseconds = 60) => async () =>
        {
            var from = _clock.Elapsed;
            lock (_lock)
            {
                Most = Math.Max(Most, ++_running);
            }
            await Task.Delay(milliseconds);
            lock (_lock)
            {
                _running--;
                Done.Add((name, from, _clock.Elapsed));
            }
            return milliseconds;
        };
    }

    [Test]
    public async Task OneAddress_IsPingedOneAtATime_WithAQuietBetween()
    {
        var gate = new V2pnCalmGate(12, Pause);
        var meter = new Meter();

        await Task.WhenAll(Enumerable.Range(0, 3).Select(i => gate.RunAsync("entry.example", meter.Ping($"{i}"))));

        await meter.Most.Should().BeEqualTo(1);
        var done = meter.Done.OrderBy(d => d.From).ToList();
        for (var i = 1; i < done.Count; i++)
        {
            await (done[i].From - done[i - 1].To >= Pause - Slack).Should().BeTrue();
        }
    }

    [Test]
    public async Task OtherAddresses_GoOn_WhileOneWaitsItsTurn()
    {
        // A long quiet: the second ping of "a" is still waiting when everything else is done.
        var gate = new V2pnCalmGate(2, TimeSpan.FromSeconds(2));
        var meter = new Meter();
        await gate.RunAsync("a", meter.Ping("a1"));

        var again = gate.RunAsync("A", meter.Ping("a2"));
        await Task.WhenAll(gate.RunAsync("b", meter.Ping("b")), gate.RunAsync("c", meter.Ping("c")),
            gate.RunAsync("d", meter.Ping("d")));

        await again.IsCompleted.Should().BeFalse();
        await meter.Done.Count.Should().BeEqualTo(4);
        await meter.Most.Should().BeEqualTo(2);
        await again;
    }

    [Test]
    public async Task ServersWithoutAnAddress_TakeNoTurns()
    {
        var gate = new V2pnCalmGate(12, Pause);
        var meter = new Meter();

        await Task.WhenAll(gate.RunAsync(null, meter.Ping("group 1")), gate.RunAsync(" ", meter.Ping("group 2")));

        await meter.Most.Should().BeEqualTo(2);
    }

    [Test]
    public async Task AStoppedRun_LeavesTheGateOpen()
    {
        var gate = new V2pnCalmGate(1, TimeSpan.FromSeconds(30));
        var meter = new Meter();
        await gate.RunAsync("a", meter.Ping("a1"));

        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var stopped = false;
        try
        {
            await gate.RunAsync("a", meter.Ping("a2"), stop.Token);
        }
        catch (OperationCanceledException)
        {
            stopped = true;
        }

        await stopped.Should().BeTrue();
        // Neither the only slot nor another address is held by the ping that was given up.
        await (await gate.RunAsync("b", meter.Ping("b", 10))).Should().BeEqualTo(10);
        await meter.Done.Any(d => d.Name == "a2").Should().BeFalse();
    }
}
