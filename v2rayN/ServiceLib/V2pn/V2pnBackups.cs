namespace ServiceLib;

public sealed record V2pnRecoveryPoint(DateTime SavedAt, bool LanEnabled, bool TrustedOnly, string? Language);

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
    public static bool? LastRestoreSucceeded { get; private set; }
    private static string[] Names() => Directory.Exists(Folder)
        ? Directory.EnumerateFiles(Folder, "*.json").Select(p => Path.GetFileName(p)!).Where(ValidName).OrderDescending().ToArray() : [];

    public static string[] List()
    {
        lock (Gate)
        {
            try { return Names().Where(ValidPoint).ToArray(); }
            catch (Exception ex) { Logging.SaveLog(nameof(V2pnBackups), ex); return []; }
        }
    }

    private static bool ValidPoint(string name)
    {
        try { _ = Read(name); return true; }
        catch (Exception) { return false; }
    }

    public static string? ScheduledName()
    {
        lock (Gate)
        {
            if (!Waiting) return null;
            var name = File.ReadAllText(Pending);
            return ValidName(name) ? name : null;
        }
    }

    private static void WriteAtomic(string path, byte[] data)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(data);
                stream.Flush(true);
            }
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static string Checksum(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes))[..12].ToLowerInvariant();
    public static bool Capture(bool automatic = false)
    {
        lock (Gate)
        {
            try
            {
                if (!File.Exists(Current)) return false;
                var existing = Names();
                var last = existing.FirstOrDefault();
                if (automatic && last != null)
                {
                    var pathLast = Path.Combine(Folder, last);
                    var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(pathLast);
                    if (age >= TimeSpan.Zero && age < TimeSpan.FromHours(6) && ValidPoint(last)) return true;
                }
                var bytes = File.ReadAllBytes(Current);
                var digest = Checksum(bytes);
                // Deduplicate only against an intact copy. A matching name is insufficient.
                if (last != null && last.EndsWith(digest + ".json", StringComparison.Ordinal)
                    && ValidPoint(last) && bytes.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(Folder, last)))) return true;
                if (JsonUtils.Deserialize<Config>(Encoding.UTF8.GetString(bytes).TrimStart('\ufeff'))?.UiItem == null) return false;
                Directory.CreateDirectory(Folder);
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                var path = Path.Combine(Folder, FormattableString.Invariant($"{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{digest}.json"));
                WriteAtomic(path, bytes);
                _ = Read(Path.GetFileName(path));
                var pending = Waiting ? File.ReadAllText(Pending) : "";
                foreach (var old in existing.Where(x => ValidPoint(x) && x != Path.GetFileName(path)).Skip(19).Where(x => x != pending))
                    File.Delete(Path.Combine(Folder,old));
                return true;
            }
            catch (Exception ex) { Logging.SaveLog(nameof(V2pnBackups), ex); return false; }
        }
    }

    private static Config Read(string name)
    {
        if (!ValidName(name)) throw new InvalidDataException();
        var file = new FileInfo(Path.Combine(Folder, name));
        if (file.LinkTarget != null || file.Length is 0 or > 16_777_216) throw new InvalidDataException();
        var bytes = File.ReadAllBytes(file.FullName);
        if (!name.EndsWith(Checksum(bytes) + ".json", StringComparison.Ordinal)) throw new InvalidDataException();
        var parsed = JsonUtils.Deserialize<Config>(Encoding.UTF8.GetString(bytes).TrimStart('\ufeff'));
        return parsed?.UiItem != null && ConfigTextHandler.CanInitialize(parsed) ? parsed : throw new InvalidDataException();
    }

    // A regular rollback preserves today's permissions. For unreadable settings there is
    // no trustworthy current policy to merge. Require an explicit, interactive choice.
    internal static bool RecoverDamagedSettings(Func<V2pnRecoveryPoint?, bool> confirm)
    {
        lock (Gate)
        {
            try
            {
                var current = new FileInfo(Current);
                if (!current.Exists || current.LinkTarget != null || current.Length > 16_777_216 ||
                    (Directory.Exists(Folder) && new DirectoryInfo(Folder).LinkTarget != null)) return false;
                var before = File.ReadAllBytes(Current);
                if (ConfigTextHandler.CanInitialize(JsonUtils.Deserialize<Config>(
                    Encoding.UTF8.GetString(before).TrimStart('\ufeff')))) return false;
                foreach (var name in List())
                {
                    var candidate = Read(name);
                    if (!ConfigTextHandler.CanInitialize(candidate) || candidate.Inbound is not { Count: > 0 } ||
                        candidate.Inbound[0].LocalPort is < 1 or > 65535) continue;
                    var info = new V2pnRecoveryPoint(File.GetLastWriteTime(Path.Combine(Folder, name)),
                        candidate.Inbound.Any(i => i.AllowLANConn), candidate.UiItem.V2pnTrustedLan != null,
                        candidate.UiItem.CurrentLanguage);
                    if (!confirm(info)) return false;
                    // Do not resurrect old remote control grants or development update sources.
                    candidate.UiItem.V2pnControl = EV2pnControlLevel.Off;
                    candidate.UiItem.V2pnDevMode = false;
                    candidate.UiItem.V2pnDevSource = null;
                    var json = JsonUtils.Serialize(candidate, true, true);
                    if (!ConfigTextHandler.CanInitialize(JsonUtils.Deserialize<Config>(json))) return false;
                    if (!File.ReadAllBytes(Current).AsSpan().SequenceEqual(before)) return false;
                    WriteAtomic(Path.Combine(Folder, $"damaged-{Guid.NewGuid():N}.bin"), before);
                    if (Waiting) File.Delete(Pending);
                    WriteAtomic(Current, Encoding.UTF8.GetBytes(json));
                    LastRestoreSucceeded = true;
                    RecoveredDamagedSettings = true;
                    return true;
                }
                // No copy to go back to. The servers are in the database, so V2pn can still work with default settings;
                // refusing for good left a person with an app that never starts. Only when they agree.
                if (!confirm(null) || !File.ReadAllBytes(Current).AsSpan().SequenceEqual(before)) return false;
                Directory.CreateDirectory(Folder);
                WriteAtomic(Path.Combine(Folder, $"damaged-{Guid.NewGuid():N}.bin"), before);
                if (Waiting) File.Delete(Pending);
                File.Delete(Current);
                StartedWithDefaults = true;
                return true;
            }
            catch (Exception ex) { Logging.SaveLog(nameof(V2pnBackups), ex); return false; }
        }
    }

    public static bool RecoveredDamagedSettings { get; private set; }

    /// <summary>The settings could not be read and there was no copy: this start uses the default ones.</summary>
    public static bool StartedWithDefaults { get; private set; }

    public static void Schedule(string? name)
    {
        lock (Gate)
        {
            if (name == null) { File.Delete(Pending); return; }
            _ = Read(name);
            WriteAtomic(Pending, Encoding.UTF8.GetBytes(name));
        }
    }

    private static void KeepConnection(Config old, Config current)
    {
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
        old.V2pnAlwaysOnItem = current.V2pnAlwaysOnItem;
        old.TunModeItem ??= new();
        old.SystemProxyItem = current.SystemProxyItem;
        old.WebDavItem = current.WebDavItem;
        old.TunModeItem.EnableTun = current.TunModeItem?.EnableTun ?? false;
        old.UiItem.V2pnLanWarned = current.UiItem.V2pnLanWarned;
        old.UiItem.V2pnAutostartArg = current.UiItem.V2pnAutostartArg;
        // Which providers' tabs are installed is written only here: with an older list V2pn takes a tab that came later for
        // a leftover and deletes its files.
        old.UiItem.V2pnCameFrom = current.UiItem.V2pnCameFrom;
        old.UiItem.V2pnMarker = current.UiItem.V2pnMarker;
        old.UiItem.V2pnTab = current.UiItem.V2pnTab;
        old.UiItem.V2pnPartnerRoutesOffered = current.UiItem.V2pnPartnerRoutesOffered;
        // The route in use is in the database and stays, so the source of the lists it names stays with it. The other source
        // has no such lists, and the next update of them would leave a route no core accepts.
        if (current.ConstItem != null)
        {
            old.ConstItem ??= new();
            old.ConstItem.GeoSourceUrl = current.ConstItem.GeoSourceUrl;
            old.ConstItem.SrsSourceUrl = current.ConstItem.SrsSourceUrl;
            old.ConstItem.RouteRulesTemplateSourceUrl = current.ConstItem.RouteRulesTemplateSourceUrl;
        }
    }

    // Only return section names. The UI never needs to see account details or saved secrets.
    public static string[] Preview(string name, Config current)
    {
        lock (Gate)
        {
            var old = Read(name);
            KeepConnection(old, current);
            static Dictionary<string, JsonElement> Sections(Config config) =>
                JsonElement.Parse(JsonUtils.Serialize(config, true, true)).EnumerateObject()
                    .ToDictionary(p => p.Name, p => p.Value);
            var a = Sections(old);
            var b = Sections(current);
            return a.Keys.Union(b.Keys).Where(key =>
                !a.TryGetValue(key, out var before) || !b.TryGetValue(key, out var after)
                || !JsonElement.DeepEquals(before, after)).ToArray();
        }
    }

    public static Config RestoreAtStartup(Config current)
    {
        lock (Gate)
        {
            if (!Waiting) return current;
            try
            {
                LastRestoreSucceeded = false;
                var name = File.ReadAllText(Pending);
                // Consume before committing. A crash or bad snapshot must not replay the request.
                File.Delete(Pending);
                var old = Read(name);
                if (!Capture()) return current;
                KeepConnection(old, current);
                var json = JsonUtils.Serialize(old,true,true);
                if (string.IsNullOrEmpty(json)) return current;
                WriteAtomic(Current, Encoding.UTF8.GetBytes(json));
                LastRestoreSucceeded = true;
                return old;
            }
            catch (Exception ex) { Logging.SaveLog(nameof(V2pnBackups), ex); return current; }
        }
    }
}
