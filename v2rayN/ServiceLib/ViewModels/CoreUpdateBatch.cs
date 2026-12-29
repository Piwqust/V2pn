namespace ServiceLib.ViewModels;

/// <summary>One manual update. A finished check only needs a restart if it actually delivered an update.</summary>
internal sealed class CoreUpdateBatch
{
    private readonly Dictionary<ECoreType, string> _archives = [];
    public async Task ValidateAsync(Func<ECoreType,string,Task<bool>> check)
    {
        foreach (var (type,path) in _archives.ToArray())
        {
            if (!File.Exists(path) || !await check(type, path))
                _archives.Remove(type);
        }
    }

    public bool GeoChanged { get; set; }
    public string? GuiArchive { get; set; }

    // UpdateService reports progress, no newer version and rejected downloads with success == false.
    // Only its success callback carries the path of a verified archive.
    public void OnCoreDownload(ECoreType type, bool success, string message)
    {
        if (success && type != ECoreType.v2rayN && !string.IsNullOrEmpty(message))
        {
            _archives[type] = message;
        }
    }

    public async Task ApplyAsync(Func<Task> stop, Func<ECoreType, string, Task> install, Action reload)
    {
        var ready = _archives.Where(pair => File.Exists(pair.Value)).ToArray();
        if (ready.Length == 0)
        {
            // Reload itself restarts the core. A separate stop is only needed to replace a running executable.
            if (GeoChanged)
            {
                reload();
            }
            return;
        }

        try
        {
            await stop();
            foreach (var (type, archive) in ready)
            {
                await install(type, archive);
            }
        }
        finally
        {
            // A file error must not leave the system proxy pointing at a stopped core.
            reload();
        }
    }

    // UpdateGeoFileAll reports success even if all downloads failed. It also rewrites identical files.
    // Compare the actual lists, including sing-box rules and any files supplied by the mirrors.
    public static Dictionary<string, string> GeoHashes(string bin)
    {
        var rules = Path.Combine(bin, "srss");
        var files = V2pnGeoMirror.Files.Concat(Global.OtherGeoUrls.Select(url => Path.GetFileName(url)))
            .Select(name => Path.Combine(bin, name));
        if (Directory.Exists(rules))
        {
            files = files.Concat(Directory.EnumerateFiles(rules, "*.srs"));
        }
        var hashes = new Dictionary<string, string>();
        foreach (var path in files.Where(File.Exists))
        {
            try
            {
                hashes[path] = V2pnGeoMirror.Sha256(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A file in use must not prevent the rest of the lists from being updated.
                Logging.SaveLog(nameof(CoreUpdateBatch), ex);
            }
        }
        return hashes;
    }

    public static bool ListsChanged(IReadOnlyDictionary<string, string> before, string bin) =>
        GeoHashes(bin).Any(pair => !before.TryGetValue(pair.Key, out var hash) || hash != pair.Value);
}
