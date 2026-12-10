namespace ServiceLib.Tests.V2pn;

/// <summary>
/// The wait for a local port after the old core was stopped. The property that matters most: only a core from V2pn's
/// own folder is ever stopped; the original v2rayN, which uses the same 10808, is the person's own program.
/// </summary>
public class V2pnPortWaitTests
{
    private const string Bin = @"C:\Users\x\AppData\Local\Programs\V2pn\bin";
    private static readonly V2pnPortHolder OwnCore = new(4242, Bin + @"\xray\xray.exe");
    private static readonly V2pnPortHolder OtherClient = new(777, @"C:\Users\x\AppData\Local\Programs\v2rayN\bin\xray\xray.exe");

    private sealed class Port
    {
        public int BusyFor;                 // probes that find it busy before it frees up (-1: never)
        public int Probes;
        public readonly List<int> Killed = [];
        public bool KillFrees;
        public V2pnPortHolder? Holder;

        public bool Busy(int _)
        {
            Probes++;
            return BusyFor < 0 || Probes <= BusyFor;
        }

        public bool Kill(int pid)
        {
            Killed.Add(pid);
            if (KillFrees)
            {
                BusyFor = 0;
            }
            return true;
        }
    }

    private static Task<V2pnPortWaitResult> Run(Port port, int tries = 12) =>
        V2pnPortWait.WaitFreeAsync(10808, Bin, port.Busy, _ => port.Holder, port.Kill, _ => Task.CompletedTask, tries: tries);

    [Test]
    public async Task APortThatIsFree_NeedsNoQuestionsAsked()
    {
        var port = new Port { BusyFor = 0, Holder = OwnCore };

        var result = await Run(port);

        await result.Free.Should().BeTrue();
        await port.Probes.Should().BeEqualTo(1);
        await port.Killed.Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task ASlowExit_IsWaitedFor()
    {
        var port = new Port { BusyFor = 5, Holder = OwnCore };

        var result = await Run(port);

        await result.Free.Should().BeTrue();
        await result.StoppedOwnCore.Should().BeFalse();
        await port.Killed.Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task AnOwnCoreThatWillNotLeave_IsStopped_AndThePortIsFree()
    {
        // 2026-12-09 19:24 and 2026-12-10 02:25: V2pn's own core held the port and V2pn called it another program.
        var port = new Port { BusyFor = -1, Holder = OwnCore, KillFrees = true };

        var result = await Run(port);

        await result.Free.Should().BeTrue();
        await result.StoppedOwnCore.Should().BeTrue();
        await port.Killed.Count.Should().BeEqualTo(1);
        await port.Killed[0].Should().BeEqualTo(4242);
    }

    [Test]
    public async Task AnotherProgramOnThePort_IsNeverStopped()
    {
        var port = new Port { BusyFor = -1, Holder = OtherClient };

        var result = await Run(port);

        await result.Free.Should().BeFalse();
        await result.Holder!.Pid.Should().BeEqualTo(777);
        await port.Killed.Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task AHolderWindowsDoesNotName_IsNeverStopped()
    {
        var port = new Port { BusyFor = -1, Holder = null };

        var result = await Run(port);

        await result.Free.Should().BeFalse();
        await result.Holder.Should().BeNull();
        await port.Killed.Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task AHolderWithoutAFile_IsNeverStopped()
    {
        // Windows gave a process number but not its file: it cannot be shown to be V2pn's own.
        var port = new Port { BusyFor = -1, Holder = new V2pnPortHolder(31, null) };

        var result = await Run(port);

        await result.Free.Should().BeFalse();
        await port.Killed.Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task AnOwnCoreThatSurvivesTheKill_LeavesThePortBusy()
    {
        var port = new Port { BusyFor = -1, Holder = OwnCore, KillFrees = false };

        var result = await Run(port, tries: 3);

        await result.Free.Should().BeFalse();
        await result.StoppedOwnCore.Should().BeFalse();
        await port.Killed.Count.Should().BeEqualTo(1);
    }

    [Test]
    public async Task TheWaitIsBounded()
    {
        var port = new Port { BusyFor = -1, Holder = OtherClient };

        await Run(port, tries: 12);

        // One probe plus twelve more, once: nothing loops on a foreign holder.
        await port.Probes.Should().BeEqualTo(13);
    }
}
