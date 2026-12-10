namespace ServiceLib.Tests.V2pn;

/// <summary>Questions to a local port are answered at once: a free port is refused without Windows' 2 s of SYN retries.</summary>
public class V2pnLoopbackTests
{
    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    [Test]
    public async Task Knock_IsRefusedAtOnceWhenNothingListens()
    {
        var port = FreePort();
        var watch = Stopwatch.StartNew();
        var answer = await V2pnLoopback.KnockAsync(port, TimeSpan.FromSeconds(3));
        await answer.Should().BeEqualTo(V2pnLoopback.Answer.Refused);
        // Without the option Windows takes about 2 s here.
        await (watch.ElapsedMilliseconds < 1000).Should().BeTrue();
    }

    [Test]
    public async Task Knock_IsAcceptedByAListener()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            await (await V2pnLoopback.KnockAsync(port, TimeSpan.FromSeconds(3))).Should().BeEqualTo(V2pnLoopback.Answer.Accepted);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Test]
    public async Task WaitListening_EndsWhenTheListenerComesUp()
    {
        var port = FreePort();
        var listener = new TcpListener(IPAddress.Loopback, port);
        var up = Task.Run(async () =>
        {
            await Task.Delay(200);
            listener.Start();
        });
        try
        {
            var watch = Stopwatch.StartNew();
            var listening = await V2pnLoopback.WaitListeningAsync(port, TimeSpan.FromSeconds(5), () => false);
            await listening.Should().BeTrue();
            // Seen within a few steps of coming up, far from the limit.
            await (watch.ElapsedMilliseconds < 2000).Should().BeTrue();
        }
        finally
        {
            await up;
            listener.Stop();
        }
    }

    [Test]
    public async Task WaitListening_StopsWhenTheProcessIsGone()
    {
        var port = FreePort();
        var watch = Stopwatch.StartNew();
        var listening = await V2pnLoopback.WaitListeningAsync(port, TimeSpan.FromSeconds(5), () => watch.ElapsedMilliseconds > 100);
        await listening.Should().BeFalse();
        await (watch.ElapsedMilliseconds < 2000).Should().BeTrue();
    }

    [Test]
    public async Task WaitListening_GivesUpAtTheLimit()
    {
        var port = FreePort();
        var watch = Stopwatch.StartNew();
        var listening = await V2pnLoopback.WaitListeningAsync(port, TimeSpan.FromMilliseconds(300), () => false);
        await listening.Should().BeFalse();
        await (watch.ElapsedMilliseconds < 1500).Should().BeTrue();
        await (await V2pnLoopback.WaitListeningAsync(0, TimeSpan.FromSeconds(1), () => false)).Should().BeFalse();
    }
}
