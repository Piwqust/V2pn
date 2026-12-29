using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;
using ServiceLib;

namespace AmazTool;

/// <summary>First protected upgrade from a Windows version that predates the in-app handshake.</summary>
internal static partial class InstallFlow
{
    [SupportedOSPlatform("windows")]
    internal static void FromRunningClient(int pid, string zip)
    {
        using var owner = Process.GetProcessById(pid);
        var path = ProcessPath(owner) ?? throw new InvalidOperationException();
        var root = Path.GetDirectoryName(path)!;
        if (!IsInstalledApp(owner, new Installer(root, Log)) || owner.HasExited)
            throw new InvalidOperationException("The selected process is not V2pn.");
        var pending = Path.Combine(root, "guiTemps", "V2pnUpdate");
        var package = Path.GetFullPath(zip);
        if (!string.Equals(Path.GetDirectoryName(package), pending, Utils.GetPathComparison())
            || !Path.GetFileName(package).StartsWith("V2pn-", StringComparison.Ordinal)
            || !package.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || !File.Exists(package))
            throw new InvalidOperationException("Use the signed pending package in guiTemps/V2pnUpdate.");
        Run(package, pid, root, standalone: true);
    }

    internal static V2pnUpdatePlan ReadActiveProfile(string root, Func<int, int> xrayOwner)
    {
        using var input = File.OpenRead(Path.Combine(root, "guiConfigs", "guiNConfig.json"));
        using var doc = JsonDocument.Parse(input);
        var config = doc.RootElement;
        var inbound = config.GetProperty("Inbound")[0];
        var port = inbound.GetProperty("LocalPort").GetInt32();
        var lan = inbound.GetProperty("AllowLANConn").GetBoolean();
        var mode = config.GetProperty("SystemProxyItem").GetProperty("SysProxyType").GetInt32();
        var id = config.GetProperty("IndexId").GetString();
        if (string.IsNullOrWhiteSpace(id) || mode is not (1 or 2) ||
            config.GetProperty("TunModeItem").GetProperty("EnableTun").GetBoolean() ||
            lan && (inbound.TryGetProperty("NewPort4LAN", out var separate) && separate.GetBoolean() ||
                config.GetProperty("UiItem").TryGetProperty("V2pnTrustedLan", out var trusted) &&
                trusted.ValueKind != JsonValueKind.Null))
            throw new InvalidDataException("This connection requires a different preflight.");

        var url = config.GetProperty("SpeedTestItem").GetProperty("SpeedPingTestUrl").GetString();
        var core = xrayOwner(port);
        if (core <= 0 || string.IsNullOrWhiteSpace(url))
            throw new InvalidDataException("The active Xray proxy cannot be verified.");
        return new(true, port, lan, lan, mode, false, url, V2pnUpdatePlan.CheckedCore,
            V2pnUpdatePlan.HashFile(Path.Combine(root, "binConfigs", "config.json")),
            V2pnUpdatePlan.HashId(id), core, 0);
    }
}
