namespace ServiceLib;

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

    public static Task<bool> CheckAsync(ECoreType type, string executable, string configPath, CancellationToken token = default)
        => string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath)
            ? Task.FromResult(false) : RunAsync(type, executable, Path.GetFullPath(configPath), token);

    public static Task<bool> CheckVersionAsync(ECoreType type, string executable, CancellationToken token = default)
        => RunAsync(type, executable, null, token);

    internal static bool Matches(ECoreType type, string output) => type switch
    {
        ECoreType.Xray => output.StartsWith("Xray ", StringComparison.OrdinalIgnoreCase),
        ECoreType.sing_box => output.StartsWith("sing-box version ", StringComparison.OrdinalIgnoreCase),
        ECoreType.mihomo => output.StartsWith("Mihomo ", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    // Drain both streams. No generated configuration, paths, subscription keys or output go to the log.
    private static async Task<string> DrainAsync(StreamReader stream, CancellationToken token)
    {
        var prefix = new StringBuilder(128);
        var buffer = new char[1024];
        int n;
        while ((n = await stream.ReadAsync(buffer.AsMemory(), token)) > 0)
        {
            prefix.Append(buffer, 0, Math.Min(n, 128 - prefix.Length));
        }
        return prefix.ToString().TrimStart();
    }

    private static async Task<bool> RunAsync(ECoreType type, string executable, string? path, CancellationToken token)
    {
        if (!Supported(type) || !File.Exists(executable) || token.IsCancellationRequested)
        {
            return false;
        }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(12));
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
                return false;
            }
            var output = DrainAsync(process.StandardOutput, limit.Token);
            var errors = DrainAsync(process.StandardError, limit.Token);
            await Task.WhenAll(output, errors, process.WaitForExitAsync(limit.Token)).WaitAsync(limit.Token);
            return process.ExitCode == 0 && (path != null || Matches(type, await output) || Matches(type, await errors));
        }
        catch (Exception ex)
        {
            if (started)
            {
                try { if (!process.HasExited) { process.Kill(entireProcessTree: true); } } catch { }
            }
            Logging.SaveLog($"V2pn: {type} validation failed ({ex.GetType().Name})");
            return false;
        }
    }
}
