namespace ServiceLib;

/// <summary>What the core made of a configuration.</summary>
/// <param name="Accepted">False only when the core turned it down (or could not be run at all).</param>
/// <param name="Error">The core's own reason, redacted, when it gave one V2pn can read.</param>
/// <param name="TimedOut">The check did not end in time, which says nothing about the configuration.</param>
public sealed record V2pnPreflightResult(bool Accepted, V2pnCoreError? Error = null, bool TimedOut = false);

/// <summary>Validate the exact bytes that will be installed, without starting a proxy or using elevation.</summary>
public static class V2pnCorePreflight
{
    internal static bool Supported(ECoreType type) => type is ECoreType.Xray or ECoreType.sing_box or ECoreType.mihomo;

    internal static string[] Arguments(ECoreType type, string? configPath, string assets) =>
        (type, configPath) switch
        {
            (ECoreType.Xray, null) => ["version"],
            (ECoreType.sing_box, null) => ["version"],
            (ECoreType.mihomo, null) => ["-v"],
            (ECoreType.Xray, string path) => ["run", "-test", "-c", path],
            (ECoreType.sing_box, string path) => ["check", "-c", path],
            (ECoreType.mihomo, string path) => ["-t", "-d", assets, "-f", path],
            _ => [],
        };

    // The first run of a core after a start of the computer reads the rule lists from a cold disk, often with a virus
    // scanner between. A slow check is not a refusal: the start that follows has the last word, as it did before.
    internal static readonly TimeSpan ConfigLimit = TimeSpan.FromSeconds(12);

    // A core that was unpacked a moment ago is scanned whole before its first line comes out.
    internal static readonly TimeSpan VersionLimit = TimeSpan.FromSeconds(45);

    public static async Task<V2pnPreflightResult> CheckAsync(ECoreType type, string executable, string configPath,
        CancellationToken token = default, TimeSpan? limit = null)
    {
        if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath))
        {
            return new(false);
        }
        var (code, lines, timedOut) = await RunAsync(type, executable, Path.GetFullPath(configPath), limit ?? ConfigLimit, token);
        return code == 0 ? new(true)
            : timedOut ? new(true, TimedOut: true)
            : new(false, V2pnCoreError.Read(lines));
    }

    public static async Task<bool> CheckVersionAsync(ECoreType type, string executable, CancellationToken token = default)
    {
        var (code, lines, _) = await RunAsync(type, executable, null, VersionLimit, token);
        return code == 0 && lines.Any(line => Matches(type, line.TrimStart()));
    }

    internal static bool Matches(ECoreType type, string output) => type switch
    {
        ECoreType.Xray => output.StartsWith("Xray ", StringComparison.OrdinalIgnoreCase),
        ECoreType.sing_box => output.StartsWith("sing-box version ", StringComparison.OrdinalIgnoreCase),
        ECoreType.mihomo => output.StartsWith("Mihomo ", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    // Drain both streams and keep their last lines: the reason of a refusal comes last. None of it goes to the log as it
    // is, since a core quotes the configuration (addresses, keys, paths); V2pnCoreError.Read redacts what is shown.
    private const int KeptLines = 60;
    private const int KeptLength = 4096;

    private static async Task<List<string>> DrainAsync(StreamReader stream, CancellationToken token)
    {
        var kept = new Queue<string>(KeptLines);
        while (await stream.ReadLineAsync(token) is { } line)
        {
            if (kept.Count == KeptLines)
            {
                kept.Dequeue();
            }
            kept.Enqueue(line.Length <= KeptLength ? line : line[..KeptLength]);
        }
        return [.. kept];
    }

    private static async Task<(int? Code, List<string> Lines, bool TimedOut)> RunAsync(ECoreType type, string executable,
        string? path, TimeSpan time, CancellationToken token)
    {
        if (!Supported(type) || !File.Exists(executable) || token.IsCancellationRequested)
        {
            return (null, [], false);
        }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(time);
        using var process = new Process();
        var started = false;
        try
        {
            var assets = path == null ? string.Empty : Utils.GetBinPath("");
            var info = process.StartInfo = new ProcessStartInfo
            {
                FileName = Path.GetFullPath(executable),
                WorkingDirectory = Path.GetDirectoryName(path ?? Path.GetFullPath(executable))!,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (var arg in Arguments(type, path, assets))
            {
                info.ArgumentList.Add(arg);
            }
            if (type == ECoreType.Xray && path != null)
            {
                info.Environment[Global.XrayLocalAsset] = assets;
                info.Environment[Global.XrayLocalCert] = assets;
            }
            started = process.Start();
            if (!started)
            {
                return (null, [], false);
            }
            var output = DrainAsync(process.StandardOutput, limit.Token);
            var errors = DrainAsync(process.StandardError, limit.Token);
            await Task.WhenAll(output, errors, process.WaitForExitAsync(limit.Token)).WaitAsync(limit.Token);
            return (process.ExitCode, [.. await output, .. await errors], false);
        }
        catch (Exception ex)
        {
            if (started)
            {
                try { if (!process.HasExited) { process.Kill(entireProcessTree: true); } } catch { }
            }
            var timedOut = ex is OperationCanceledException && !token.IsCancellationRequested;
            Logging.SaveLog(timedOut ? $"V2pn: the {type} check did not end in {time.TotalSeconds:0} s"
                : $"V2pn: {type} validation failed ({ex.GetType().Name})");
            return (null, [], timedOut);
        }
    }
}
