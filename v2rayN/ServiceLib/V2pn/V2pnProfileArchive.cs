using System.IO.Compression;

namespace ServiceLib;

// Full profile import/export. Keep configuration, database and custom server files together.
// Never export local history, temporary saves, restore requests, or open SQLite sidecars.
public static class V2pnProfileArchive
{
    internal const string Database = "guiNDB.db";
    private const string DirectoryName = "guiConfigs";
    private static readonly string[] Sidecars = ["-wal", "-shm", "-journal"];

    internal static bool Include(string name)
    {
        if (name.StartsWith("v2pn-week.json", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("v2pn-delays.json", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("v2pnTabUsage.json", StringComparison.OrdinalIgnoreCase) ||
            name.Equals(Global.ConfigFileName + "_temp", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) return false;
        return !Sidecars.Any(suffix => name.Equals(Database + suffix, StringComparison.OrdinalIgnoreCase));
    }

    private static void Check(string folder)
    {
        var config = Path.Combine(folder, Global.ConfigFileName);
        if (!File.Exists(config) || new FileInfo(config).Length > 16_777_216 ||
            JsonUtils.Deserialize<Config>(File.ReadAllText(config)) is not { UiItem: not null, Inbound.Count: > 0 })
            throw new InvalidDataException("Invalid profile settings.");
        // Both callers supply a private staging copy. Reading a WAL database can create new
        // -wal/-shm files, so checkpoint the snapshot itself and return it to single-file mode.
        var database = Path.Combine(folder, Database);
        if (!File.Exists(database)) throw new InvalidDataException("Profile database is missing.");
        using var db = new SQLiteConnection(database, SQLiteOpenFlags.ReadWrite, false);
        if (db.ExecuteScalar<string>("PRAGMA quick_check(1)") != "ok" ||
            db.ExecuteScalar<int>("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('ProfileItem', 'SubItem')") != 2)
            throw new InvalidDataException("Invalid profile database.");
        if (!db.ExecuteScalar<string>("PRAGMA journal_mode=DELETE").Equals("delete", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Could not consolidate the staged database.");
    }

    internal static void CopyFiles(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in new DirectoryInfo(source).EnumerateFiles())
        {
            if (file.Name.Equals(Database, StringComparison.OrdinalIgnoreCase) || file.Extension == file.Name ||
                !Include(file.Name) || file.LinkTarget != null) continue;
            file.CopyTo(Path.Combine(destination, file.Name));
        }
        // The export may go to a different WebDAV host. Its configuration stays on this device.
        var path = Path.Combine(destination, Global.ConfigFileName);
        var config = JsonUtils.Deserialize<Config>(File.ReadAllText(path)) ?? throw new InvalidDataException();
        config.WebDavItem = new();
        File.WriteAllText(path, JsonUtils.Serialize(config, true, true));
    }

    internal static void Publish(string folder, string archive)
    {
        Check(folder);
        var temp = archive + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                foreach (var file in Directory.EnumerateFiles(folder))
                {
                    var name = Path.GetFileName(file);
                    if (Include(name)) zip.CreateEntryFromFile(file, DirectoryName + "/" + name, CompressionLevel.Optimal);
                }
            }
            File.Move(temp, archive, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    // Older backups have one extra top-level v2rayN_<timestamp> directory.
    internal static void Stage(string archive, string folder, Config current)
    {
        using var zip = ZipFile.OpenRead(archive);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? prefix = null;
        long remaining = 1L << 30;
        foreach (var item in zip.Entries)
        {
            var path = item.FullName.Replace('\\', '/');
            if (path.EndsWith('/') && item.Length == 0) continue;
            var parts = path.Split('/');
            if (parts.Length is < 2 or > 3 || parts[^2] != DirectoryName || parts.Any(x => x is "" or "." or ".."))
                throw new InvalidDataException("Unexpected profile directory.");
            var name = parts[^1];
            prefix ??= path[..^name.Length];
            if (prefix != path[..^name.Length] || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.Contains(':') || name.TrimEnd('.', ' ') != name || !names.Add(name) || names.Count > 8192 ||
                item.Length > remaining) throw new InvalidDataException("Invalid profile entry.");
            remaining -= item.Length;
            if (Sidecars.Any(s => name.Equals(Database + s, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Unfinished SQLite transaction.");
            if (!Include(name)) continue;
            item.ExtractToFile(Path.Combine(folder, name), overwrite: false);
        }
        Check(folder);
        var pathConfig = Path.Combine(folder, Global.ConfigFileName);
        var cfg = JsonUtils.Deserialize<Config>(File.ReadAllText(pathConfig))!;
        cfg.WebDavItem = current.WebDavItem;
        cfg.Inbound = current.Inbound;
        cfg.UiItem.V2pnTrustedLan = current.UiItem.V2pnTrustedLan;
        cfg.UiItem.V2pnControl = current.UiItem.V2pnControl;
        cfg.UiItem.V2pnDevMode = current.UiItem.V2pnDevMode;
        cfg.UiItem.V2pnDevSource = current.UiItem.V2pnDevSource;
        cfg.V2pnKillSwitchItem = current.V2pnKillSwitchItem;
        cfg.V2pnAlwaysOnItem = current.V2pnAlwaysOnItem;
        var json = JsonUtils.Serialize(cfg, true, true);
        if (string.IsNullOrEmpty(json)) throw new InvalidDataException();
        File.WriteAllText(pathConfig, json);
    }

    private const string StagePrefix = ".profile-";
    private const string FailedMark = "v2pn-restore-failed.tmp";

    internal static string NewStage(string target) => Path.Combine(target, StagePrefix + Guid.NewGuid().ToString("N"));

    /// <summary>A file of the profile that is a link cannot be replaced as a whole; known before V2pn goes down for the restore.</summary>
    internal static bool HasLinkedFiles(string stage, string target) =>
        Directory.GetFiles(stage).Any(file => new FileInfo(Path.Combine(target, Path.GetFileName(file))).LinkTarget != null);

    /// <summary>Files of the old profile that a failed restore could not put back: the only case its folder must stay.</summary>
    internal static bool HoldsOriginals(string stage)
    {
        var previous = Path.Combine(stage, "previous");
        return Directory.Exists(previous) && Directory.EnumerateFileSystemEntries(previous).Any();
    }

    /// <summary>The restore runs after the window is gone, so the next start is the first that can say it failed.</summary>
    internal static void MarkFailed(string target) => File.WriteAllText(Path.Combine(target, FailedMark), string.Empty);

    /// <summary>
    /// At start: whether the last full restore failed, said once, and the leftovers of interrupted ones are gone. They
    /// hold keys and addresses of servers.
    /// </summary>
    public static bool TakeFailed(string target)
    {
        try
        {
            foreach (var stage in Directory.GetDirectories(target, StagePrefix + "*").Where(d => !HoldsOriginals(d)))
            {
                Directory.Delete(stage, true);
            }
            var mark = Path.Combine(target, FailedMark);
            if (!File.Exists(mark))
            {
                return false;
            }
            File.Delete(mark);
            return true;
        }
        catch (Exception ex)
        {
            Logging.SaveLog("V2pn profile archive", ex);
            return false;
        }
    }

    internal static void Commit(string stage, string target)
    {
        if (Sidecars.Any(s => File.Exists(Path.Combine(target, Database + s))))
            throw new IOException("SQLite database is still busy.");
        var previous = Directory.CreateDirectory(Path.Combine(stage, "previous")).FullName;
        var applied = new Stack<(string Path, string? Original)>();
        try
        {
            foreach (var file in Directory.GetFiles(stage).OrderBy(Path.GetFileName, StringComparer.Ordinal))
            {
                var name = Path.GetFileName(file);
                var dest = Path.Combine(target, name);
                if (new FileInfo(dest).LinkTarget != null) throw new IOException("Linked profile file.");
                string? old = null;
                if (File.Exists(dest))
                {
                    old = Path.Combine(previous, name);
                    File.Replace(file, dest, old);
                }
                else File.Move(file, dest);
                applied.Push((dest, old));
            }
        }
        catch
        {
            while (applied.TryPop(out var entry))
            {
                if (entry.Original != null) File.Move(entry.Original, entry.Path, true);
                else File.Delete(entry.Path);
            }
            throw;
        }
    }
}
