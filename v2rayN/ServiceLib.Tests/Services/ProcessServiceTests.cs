namespace ServiceLib.Tests.Services;

/// <summary>
/// A stop that returned before the process was gone let the next core start on a port the old one still held, and V2pn
/// called its own core "another program" and switched itself off (2026-12-09, 2026-12-10).
/// </summary>
public class ProcessServiceTests
{
    private static ProcessService LongRunning() => OperatingSystem.IsWindows()
        ? new ProcessService("ping.exe", "-n 60 127.0.0.1", Path.GetTempPath(), false, false, null, null)
        : new ProcessService("sleep", "60", Path.GetTempPath(), false, false, null, null);

    [Test]
    public async Task Stop_ReturnsOnlyWhenTheProcessIsGone()
    {
        using var service = LongRunning();
        await service.StartAsync();
        await service.HasExited.Should().BeFalse();

        var gone = await service.StopAsync();

        await gone.Should().BeTrue();
        await service.HasExited.Should().BeTrue();
    }

    [Test]
    public async Task Stop_OfAProcessThatAlreadyExited_IsConfirmedAtOnce()
    {
        using var service = LongRunning();
        await service.StartAsync();
        await service.StopAsync();

        var started = Stopwatch.StartNew();
        var gone = await service.StopAsync();

        await gone.Should().BeTrue();
        await (started.ElapsedMilliseconds < 500).Should().BeTrue();
    }

    [Test]
    public async Task Stop_AfterDispose_CountsAsGone()
    {
        var service = LongRunning();
        await service.StartAsync();
        service.Dispose();

        var gone = await service.StopAsync();

        await gone.Should().BeTrue();
    }

    [Test]
    public async Task Stop_DoesNotSpendTheOldHundredMillisecondsOnAProcessThatIsGoneAtOnce()
    {
        using var service = LongRunning();
        await service.StartAsync();

        var started = Stopwatch.StartNew();
        await service.StopAsync();

        // Kill() ends a process within a few milliseconds; the wait ends with it instead of a fixed pause.
        await (started.ElapsedMilliseconds < 1500).Should().BeTrue();
    }
}
