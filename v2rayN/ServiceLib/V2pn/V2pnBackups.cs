namespace ServiceLib;

// The running process continues saving its current config until exit. A restore is therefore
// a request for the next launch, before ConfigTextHandler reads or rewrites anything.
public static class V2pnBackups
{
    internal static readonly AsyncLocal<string?> TestFolder = new();
    private static readonly object Gate = new();
    public static string Folder => TestFolder.Value is { } d ? Path.Combine(d,"restore-points") : Utils.GetConfigPath("restore-points");
    private static string Current => TestFolder.Value is { } d ? Path.Combine(d,Global.ConfigFileName) : Utils.GetConfigPath(Global.ConfigFileName);
    private static string Pending => Path.Combine(Folder, "next.txt");
    public static bool Waiting => File.Exists(Pending);
    private static bool ValidName(string name) => Regex.IsMatch(name, @"\A[0-9]{8}-[0-9]{9}-[0-9a-f]{12}\.json\z");
    public static string[] List() => Directory.Exists(Folder)
        ? Directory.EnumerateFiles(Folder, "*.json").Select(p => Path.GetFileName(p)!).Where(ValidName).OrderDescending().ToArray() : [];

    private static string Checksum(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes))[..12].ToLowerInvariant();
    public static bool Capture(bool automatic = false)
    {
        lock (Gate)
        {
            try
            {
                if (!File.Exists(Current)) return false;
                var bytes = File.ReadAllBytes(Current);
                var digest = Checksum(bytes);
                var existing = List();
                if (existing.FirstOrDefault() is { } last &&
                    (last.EndsWith(digest + ".json", StringComparison.Ordinal)
                    || automatic && DateTime.UtcNow - File.GetLastWriteTimeUtc(Path.Combine(Folder,last)) < TimeSpan.FromHours(6))) return true;
                if (JsonUtils.Deserialize<Config>(Encoding.UTF8.GetString(bytes).TrimStart('\ufeff'))?.UiItem == null) return false;
                Directory.CreateDirectory(Folder);
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                var path = Path.Combine(Folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{digest}.json");
                File.WriteAllBytes(path + ".tmp", bytes);
                File.Move(path + ".tmp", path, true);
                var pending = Waiting ? File.ReadAllText(Pending) : "";
                foreach (var old in existing.Skip(19).Where(x => x != pending))
                    File.Delete(Path.Combine(Folder,old));
                return true;
            }
            catch (Exception ex) { Logging.SaveLog(nameof(V2pnBackups), ex); return false; }
        }
    }

    private static Config Read(string name)
    {
        if (!ValidName(name)) throw new InvalidDataException();
        var bytes = File.ReadAllBytes(Path.Combine(Folder, name));
        if (!name.EndsWith(Checksum(bytes) + ".json", StringComparison.Ordinal)) throw new InvalidDataException();
        var parsed = JsonUtils.Deserialize<Config>(Encoding.UTF8.GetString(bytes).TrimStart('\ufeff'));
        return parsed?.UiItem != null ? parsed : throw new InvalidDataException();
    }

    public static void Schedule(string? name)
    {
        lock (Gate)
        {
            if (name == null) { File.Delete(Pending); return; }
            _ = Read(name);
            File.WriteAllText(Pending + ".tmp", name);
            File.Move(Pending + ".tmp", Pending, true);
        }
    }

    public static Config RestoreAtStartup(Config current)
    {
        lock (Gate)
        {
            if (!Waiting) return current;
            try
            {
                var old = Read(File.ReadAllText(Pending));
                if (!Capture()) return current;
                // Keep today's listener, permissions, server reference and connection state.
                old.Inbound = current.Inbound;
                old.UiItem.V2pnTrustedLan = current.UiItem.V2pnTrustedLan;
                old.UiItem.V2pnTemporaryRoutes = current.UiItem.V2pnTemporaryRoutes;
                old.UiItem.V2pnControl = current.UiItem.V2pnControl;
                old.UiItem.V2pnDevMode = current.UiItem.V2pnDevMode;
                old.UiItem.V2pnDevSource = current.UiItem.V2pnDevSource;
                old.IndexId = current.IndexId;
                old.PreIndexId = current.PreIndexId;
                old.SubIndexId = current.SubIndexId;
                old.UiItem.V2pnPreferTun = current.UiItem.V2pnPreferTun;
                old.UiItem.V2pnProxyMethod = current.UiItem.V2pnProxyMethod;
                old.V2pnKillSwitchItem = current.V2pnKillSwitchItem;
                old.TunModeItem ??= new();
                old.SystemProxyItem = current.SystemProxyItem;
                old.WebDavItem = current.WebDavItem;
                old.TunModeItem.EnableTun = current.TunModeItem.EnableTun;
                var json = JsonUtils.Serialize(old,true,true);
                if (string.IsNullOrEmpty(json)) return current;
                File.WriteAllText(Current + ".restore",json);
                File.Move(Current + ".restore", Current, true);
                File.Delete(Pending);
                return old;
            }
            catch (Exception ex) { Logging.SaveLog(nameof(V2pnBackups), ex); return current; }
        }
    }
}
