namespace ServiceLib.ViewModels;

/// <summary>One manual update. A finished check only needs a restart if it actually delivered an update.</summary>
internal sealed class CoreUpdateBatch
{
    private sealed record Archive(string Path, string Digest)
    {
        // Deny writes, deletes and renames while the installer reopens the verified path on Windows.
        public FileStream? Pin()
        {
            FileStream? file = null;
            try
            {
                if (!File.Exists(Path) || new FileInfo(Path).LinkTarget != null) return null;
                file = File.OpenRead(Path);
                if (V2pnCoreDigest.Matches(Path, Digest)) return file;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Logging.SaveLog(nameof(CoreUpdateBatch), ex);
            }
            file?.Dispose();
            return null;
        }
    }

    private readonly Dictionary<ECoreType, Archive> _archives = [];
    public Func<ECoreType, Task> Rejected { get; init; } = _ => Task.CompletedTask;

    public async Task ValidateAsync(Func<ECoreType, string, Task<bool>> check)
    {
        foreach (var (type, archive) in _archives.ToArray())
        {
            using var pin = await Task.Run(archive.Pin);
            if (pin == null) await Rejected(type);
            if (pin == null || !await check(type, archive.Path))
                _archives.Remove(type);
        }
    }

    public bool GeoChanged { get; set; }
    public string? GuiArchive { get; set; }

    // UpdateService reports progress, no newer version and rejected downloads with success == false.
    // Only its success callback carries the path of a verified archive.
    public void OnCoreDownload(ECoreType type, bool success, string message, string? digest = null)
    {
        if (success && type != ECoreType.v2rayN && !string.IsNullOrEmpty(message) && digest != null)
        {
            _archives[type] = new Archive(message, digest);
        }
    }

    public async Task ApplyAsync(Func<Task> stop, Func<ECoreType, string, Task> install, Action reload,
        Func<bool>? postpone = null)
    {
        var ready = new Dictionary<ECoreType, FileStream>();
        var stopping = false;
        try
        {
            // Recheck every download before interrupting the connection, even if its version test passed.
            foreach (var (type, archive) in _archives)
            {
                if (await Task.Run(archive.Pin) is { } pin) ready.Add(type, pin);
                else await Rejected(type);
            }
            if (postpone?.Invoke() == true) return;
            if (ready.Count == 0)
            {
                if (GeoChanged) reload();
                return;
            }
            stopping = true;
            await stop();
            foreach (var (type, file) in ready)
            {
                // Unix permits replacing an open file. Check the path again after the asynchronous stop.
                using var recheck = OperatingSystem.IsWindows() ? null : await Task.Run(_archives[type].Pin);
                if (!OperatingSystem.IsWindows() && recheck == null) await Rejected(type);
                else await install(type, file.Name);
            }
        }
        finally
        {
            foreach (var file in ready.Values) file.Dispose();
            // A file error must not leave the system proxy pointing at a stopped core.
            if (stopping) reload();
        }
    }

    // The staging folder uses the fallback executable name. The installed core may use a higher-priority
    // alias. Compare every staged file, including the driver's DLL or libcronet, before skipping a restart.
    internal static bool AlreadyInstalled(string staged, string directory, IReadOnlyList<string> names)
    {
        var executable = names.Select(name => Path.Combine(directory, name)).FirstOrDefault(File.Exists);
        if (executable == null) return false;
        var found = false;
        foreach (var file in Directory.EnumerateFiles(staged))
        {
            var name = Path.GetFileName(file);
            var binary = names.Contains(name, StringComparer.OrdinalIgnoreCase);
            found |= binary;
            var target = binary ? executable : Path.Combine(directory, name);
            if (!File.Exists(target) || new FileInfo(target).LinkTarget != null
                || new FileInfo(file).Length != new FileInfo(target).Length
                || V2pnGeoMirror.Sha256(file) != V2pnGeoMirror.Sha256(target)) return false;
        }
        return found;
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
