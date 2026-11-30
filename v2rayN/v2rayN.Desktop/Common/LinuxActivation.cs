using System.Diagnostics;
using System.Text.Json;

namespace v2rayN.Desktop.Common;

[SupportedOSPlatform("linux")]
internal static class LinuxActivation
{
    private const string Accepted = "ok";
    private const string Invalid = "invalid";
    private const UnixFileMode PrivateDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private static V2pnControlEndpoint Endpoint(string instanceName)
    {
        var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        var parent = !string.IsNullOrEmpty(runtime) && Directory.Exists(runtime)
            ? runtime
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!Path.IsPathFullyQualified(parent)
            || (File.GetUnixFileMode(parent) & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) != 0)
        {
            throw new IOException("No private location for the V2pn activation socket.");
        }

        var folder = Directory.CreateDirectory(Path.Combine(parent, ".v2pn-open"), PrivateDirectory);
        if (folder.LinkTarget != null || folder.UnixFileMode != PrivateDirectory)
        {
            throw new IOException("The V2pn activation directory is not private.");
        }

        return new V2pnControlEndpoint(null, Path.Combine(folder.FullName, $"{instanceName}.sock"));
    }

    // The control service can be disabled. This socket only raises the window and passes links to its confirmation flow.
    public static V2pnControlServer? Start(string instanceName, Action<V2pnAddLink?> activate)
    {
        try
        {
            return V2pnControlServer.Start(Endpoint(instanceName), line => Task.FromResult(Receive(line, activate)), Logging.SaveLog);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(LinuxActivation), ex);
            return null;
        }
    }

    private static string Receive(string line, Action<V2pnAddLink?> activate)
    {
        try
        {
            var rawLink = JsonSerializer.Deserialize<string?>(line);
            var link = V2pnDeepLink.Parse(rawLink);
            if (rawLink != null && link == null)
            {
                return Invalid;
            }

            activate(link);
            return Accepted;
        }
        catch (JsonException)
        {
            return Invalid;
        }
    }

    public static async Task<bool> ForwardAsync(string instanceName, string[]? args)
    {
        try
        {
            var endpoint = Endpoint(instanceName);
            var line = JsonSerializer.Serialize((args ?? []).FirstOrDefault(arg => V2pnDeepLink.Parse(arg) != null));
            var wait = Stopwatch.StartNew();
            do
            {
                var answer = await V2pnControlClient.ExchangeAsync(endpoint, line, TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(1));
                if (answer != null)
                {
                    if (answer == Accepted)
                    {
                        return true;
                    }
                    break;
                }
                await Task.Delay(150);
            }
            while (wait.Elapsed < TimeSpan.FromSeconds(5));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"V2pn activation failed: {ex.Message}");
            return false;
        }

        Console.Error.WriteLine("The running V2pn instance did not accept activation.");
        return false;
    }
}
