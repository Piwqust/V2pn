using System.Text.Json;
using ServiceLib;

namespace AmazTool;

/// <summary>Save the closed profile, including SQLite sidecars, before the trial can migrate or disable it.</summary>
internal sealed class UpdateState(string root, string work)
{
    private static readonly string[] Directories = ["guiConfigs", "binConfigs"];
    private static readonly string[] GeoFiles = ["geosite.dat", "geoip.dat"];
    private readonly string _saved = Path.Combine(work, "settings");
    private readonly string _rejected = Path.Combine(work, "rejected-settings");

    internal static bool Matches(string root, V2pnUpdatePlan plan, bool checkGenerated)
    {
        try
        {
            using var file = File.OpenRead(Path.Combine(root, "guiConfigs", "guiNConfig.json"));
            using var doc = JsonDocument.Parse(file);
            var config = doc.RootElement;
            var inbound = config.GetProperty("Inbound")[0];
            var proxy = config.GetProperty("SystemProxyItem").GetProperty("SysProxyType").GetInt32();
            var hasLan = inbound.GetProperty("AllowLANConn").GetBoolean();
            var id = config.TryGetProperty("IndexId", out var value) ? value.GetString() : null;
            return !config.GetProperty("TunModeItem").GetProperty("EnableTun").GetBoolean()
                && proxy == (plan.Connected ? plan.SystemProxy ? 1 : 2 : 0)
                && V2pnUpdatePlan.HashId(id) == plan.ServerHash
                && inbound.GetProperty("LocalPort").GetInt32() == plan.Port
                && hasLan == plan.Lan
                && (!checkGenerated || plan.ConfigHash.Length == 0 ||
                    V2pnUpdatePlan.HashFile(Path.Combine(root, "binConfigs", "config.json")) == plan.ConfigHash);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or
            InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or FormatException)
        {
            return false;
        }
    }

    private static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("A profile link cannot be backed up safely.");
    }

    private static void CopyDirectory(string source, string destination)
    {
        RejectLink(source);
        Directory.CreateDirectory(destination);
        foreach (var item in Directory.EnumerateFileSystemEntries(source))
        {
            RejectLink(item);
            var target = Path.Combine(destination, Path.GetFileName(item));
            if (Directory.Exists(item)) CopyDirectory(item, target);
            else File.Copy(item, target);
        }
    }

    internal void Save()
    {
        if (Directory.Exists(_saved)) throw new IOException("Previous profile snapshot still exists.");
        Directory.CreateDirectory(_saved);
        foreach (var name in Directories)
        {
            var source = Path.Combine(root, name);
            if (Directory.Exists(source)) CopyDirectory(source, Path.Combine(_saved, name));
        }
        var bin = Path.Combine(root, "bin");
        if (!Directory.Exists(bin)) return;
        RejectLink(bin);
        foreach (var name in GeoFiles)
        {
            var source = Path.Combine(bin, name);
            if (!File.Exists(source)) continue;
            RejectLink(source);
            File.Copy(source, Path.Combine(_saved, name));
        }
    }

    internal void Restore()
    {
        Directory.CreateDirectory(_rejected);
        foreach (var name in Directories)
        {
            var live = Path.Combine(root, name);
            if (Directory.Exists(live))
            {
                RejectLink(live);
                Directory.Move(live, Path.Combine(_rejected, name));
            }
            var saved = Path.Combine(_saved, name);
            if (Directory.Exists(saved)) Directory.Move(saved, live);
        }
        var bin = Path.Combine(root, "bin");
        if (Directory.Exists(bin)) RejectLink(bin);
        foreach (var name in GeoFiles)
        {
            var saved = Path.Combine(_saved, name);
            if (!File.Exists(saved)) continue;
            Directory.CreateDirectory(bin);
            var target = Path.Combine(bin, name);
            if (File.Exists(target)) RejectLink(target);
            File.Move(saved, target, true);
        }
    }
}
