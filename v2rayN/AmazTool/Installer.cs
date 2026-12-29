using System.IO.Compression;

namespace AmazTool;

/// <summary>
/// V2pn: installs an update package so that a failure never leaves half of one version and half of
/// another. The package is unpacked next to the app first and checked; only then are files moved
/// into place, each old file going to a backup folder. If a move fails, or the new version does
/// not stay up, everything moved is put back.
///
/// Two layouts:
///  - a folder (Windows portable): files are replaced one by one; cores in bin/ that already exist
///    are left alone, because the app updates them itself and settings live beside them;
///  - a macOS bundle (V2pn.app): the whole bundle is swapped, so its code signature stays whole.
/// </summary>
internal sealed class Installer
{
    private const string WorkFolder = ".v2pn-update";

    // What gives a copy a partner's tab (ServiceLib's V2pnEdition): only a partner's package has it, never an update.
    private const string PartnerMarker = "v2pn-partner.txt";

    private readonly string _root;
    private readonly bool _bundle;
    private readonly string _stage;
    private readonly string _backup;
    private readonly string _recovery;
    private readonly Action<string> _log;
    private readonly List<(string Relative, bool HadOld)> _journal = [];
    private string? _stagedRoot;
    private bool _bundleSwapped;
    private UpdateState? _state;

    internal void SaveState()
    {
        var state = new UpdateState(_root, Work);
        state.Save();
        _state = state;
    }

    /// <param name="installRoot">The app folder, or the .app bundle on macOS.</param>
    public Installer(string installRoot, Action<string> log)
    {
        _root = Path.GetFullPath(installRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        _bundle = IsBundle(_root);
        // Same volume as the app, so every move is a rename: instant, and all or nothing per file.
        var work = Path.Combine(_bundle ? Path.GetDirectoryName(_root)! : _root, WorkFolder);
        _stage = Path.Combine(work, "stage");
        _backup = Path.Combine(work, "backup");
        _recovery = Path.Combine(work, "recovery");
        _log = log;
    }

    internal string Root => _root;
    internal string Work => Path.GetDirectoryName(_stage)!;
    internal string StagedRoot => _stagedRoot ?? throw new InvalidOperationException("Nothing staged.");

    public static bool IsBundle(string path) => path.EndsWith(".app", StringComparison.OrdinalIgnoreCase);

    /// <summary>The folder an update replaces: the bundle when the app runs from X.app/Contents/MacOS.</summary>
    public static string InstallRoot(string appDir)
    {
        var dir = Path.GetFullPath(appDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var contents = Path.GetDirectoryName(dir);
        var bundle = contents == null ? null : Path.GetDirectoryName(contents);
        return Path.GetFileName(dir) == "MacOS" && Path.GetFileName(contents) == "Contents" && bundle != null && IsBundle(bundle)
            ? bundle
            : dir;
    }

    /// <summary>The program an update must contain and that is started afterwards.</summary>
    public string AppExecutable(string? root = null) => _bundle
        ? Path.Combine(root ?? _root, "Contents", "MacOS", Utils.V2rayN)
        : Path.Combine(root ?? _root, OperatingSystem.IsWindows() ? Utils.V2rayN + ".exe" : Utils.V2rayN);

    /// <summary>
    /// Unpacks the package beside the app and checks it. Nothing of the installed app is touched;
    /// on any problem this throws and the app is as it was.
    /// </summary>
    public void Stage(string zip)
    {
        using var stream = File.OpenRead(zip);
        Stage(stream);
    }

    /// <summary><see cref="Stage(string)"/> from a package already open, the very stream that was checked.</summary>
    public void Stage(Stream zip)
    {
        if (RecoveryRequired)
        {
            throw new IOException($"An incomplete update still has a backup at {_backup}.");
        }
        DeleteWork();
        if (Directory.Exists(_stage))
        {
            throw new IOException($"The previous staging folder could not be cleared: {_stage}.");
        }
        Directory.CreateDirectory(_stage);
        var stageFull = _stage + Path.DirectorySeparatorChar;
        var links = new List<(string Path, string Target)>();

        using (var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true))
        {
            foreach (var entry in archive.Entries)
            {
                var name = entry.FullName.Replace('\\', '/');
                var target = Path.GetFullPath(Path.Combine(_stage, name));
                if (!target.StartsWith(stageFull, Utils.GetPathComparison()))
                {
                    throw new InvalidDataException($"The package has an entry outside its folder: {entry.FullName}");
                }
                if (name.EndsWith('/'))
                {
                    Directory.CreateDirectory(target);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);

                // Unix mode from the zip (written by ditto/zip on macOS): type in the top bits, then rwx.
                var mode = (entry.ExternalAttributes >> 16) & 0xFFFF;
                if (!OperatingSystem.IsWindows() && (mode & 0xF000) == 0xA000)
                {
                    using var reader = new StreamReader(entry.Open());
                    var link = reader.ReadToEnd();
                    if (link.Length == 0 || Path.IsPathRooted(link) || link.Contains('\\') || link.Split('/').Contains(".."))
                    {
                        throw new InvalidDataException($"The package has an unsafe symbolic link: {entry.FullName}");
                    }
                    links.Add((target, link));
                    continue;
                }
                ExtractChecked(entry, target, name);
                if (!OperatingSystem.IsWindows() && (mode & 0x1FF) != 0)
                {
                    File.SetUnixFileMode(target, (UnixFileMode)(mode & 0x1FF));
                }
            }
        }

        // One top folder holds the app ("V2pn/" or "V2pn.app/"); anything else is not a V2pn package.
        var top = Directory.GetDirectories(_stage);
        if (top.Length != 1 || Directory.GetFiles(_stage).Length != 0)
        {
            throw new InvalidDataException("The package must hold a single top folder.");
        }
        if (_bundle != IsBundle(top[0]))
        {
            throw new InvalidDataException("The package is for another system.");
        }
        foreach (var (path, target) in links)
        {
            if (!Utils.IsPathUnderDirectory(top[0], path)
                || !Utils.IsPathUnderDirectory(top[0], Path.Combine(Path.GetDirectoryName(path)!, target)))
            {
                throw new InvalidDataException($"The package has a symbolic link outside its folder: {path}");
            }
            File.CreateSymbolicLink(path, target);
        }
        if (!File.Exists(AppExecutable(top[0])))
        {
            throw new InvalidDataException($"The package has no {Utils.V2rayN} program.");
        }
        _stagedRoot = top[0];
    }

    /// <summary>Called after each file is unpacked; tests use it to make a file vanish the way it did on a Mac.</summary>
    internal Action<string>? Extracted { get; init; }

    /// <summary>
    /// Unpacks one file and checks it is all there. On a Mac (1.3.0 to 1.4.0) the mihomo core was gone right after it was
    /// written, and the whole update failed for good. A file that does not come out whole is written once more; a core
    /// (under bin/) that still does not is taken from the installed copy, which the app keeps up to date on its own
    /// anyway, rather than leave the person on the old version.
    /// </summary>
    private void ExtractChecked(ZipArchiveEntry entry, string target, string name)
    {
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            entry.ExtractToFile(target, true);
            Extracted?.Invoke(target);
            var info = new FileInfo(target);
            if (info.Exists && info.Length == entry.Length)
            {
                return;
            }
            _log($"{entry.FullName}: {(info.Exists ? $"{info.Length} of {entry.Length} bytes" : "gone right after it was written")} (try {attempt})");
            if (attempt == 1)
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
            }
        }
        var inside = name.IndexOf('/') is var slash and > 0 ? name[(slash + 1)..] : name;
        var installed = Path.Combine(_root, inside.Replace('/', Path.DirectorySeparatorChar));
        var core = inside.StartsWith("bin/", StringComparison.Ordinal) || inside.StartsWith("Contents/MacOS/bin/", StringComparison.Ordinal);
        if (core && File.Exists(installed))
        {
            File.Copy(installed, target, true);
            _log($"{entry.FullName}: the installed core is kept instead");
            return;
        }
        throw new IOException($"{entry.FullName} was not written completely.");
    }

    /// <summary>Moves the staged version into place. On failure everything is put back and this throws.</summary>
    public void Swap()
    {
        if (_stagedRoot == null)
        {
            throw new InvalidOperationException("Nothing is staged.");
        }
        try
        {
            File.WriteAllText(_recovery, string.Empty);
            if (_bundle)
            {
                KeepPartnerMarker();
                Directory.CreateDirectory(_backup);
                Directory.Move(_root, Path.Combine(_backup, Path.GetFileName(_root)));
                _bundleSwapped = true;
                Directory.Move(_stagedRoot, _root);
                return;
            }

            foreach (var file in Directory.EnumerateFiles(_stagedRoot, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(_stagedRoot, file);
                var target = Path.Combine(_root, relative);
                var exists = File.Exists(target);
                if (exists && IsCore(relative))
                {
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (exists)
                {
                    var saved = Path.Combine(_backup, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                    Retry(() => File.Move(target, saved, true));
                }
                _journal.Add((relative, exists));
                Retry(() => File.Move(file, target));
            }
        }
        catch (Exception ex)
        {
            _log($"Replacing files failed: {ex.Message}");
            Rollback();
            throw;
        }
    }

    /// <summary>
    /// A partner build of V2pn 1.2 keeps its tab through the update to the version that moves its marker into the
    /// settings (V2pnEdition): the bundle is swapped whole, so the marker is copied into the staged bundle first. A folder
    /// install needs nothing, as files the package does not carry are left where they are. Nothing writes new markers.
    /// </summary>
    private void KeepPartnerMarker()
    {
        var kept = Path.Combine(_root, "Contents", "MacOS", PartnerMarker);
        var staged = Path.Combine(_stagedRoot!, "Contents", "MacOS", PartnerMarker);
        if (File.Exists(kept) && !File.Exists(staged))
        {
            File.Copy(kept, staged);
            _log($"Kept {PartnerMarker}");
        }
    }

    /// <summary>Puts back everything <see cref="Swap"/> moved.</summary>
    public void Rollback()
    {
        if (_bundle)
        {
            if (!_bundleSwapped)
            {
                File.Delete(_recovery);
                return;
            }
            var saved = Path.Combine(_backup, Path.GetFileName(_root));
            if (Directory.Exists(_root))
            {
                Directory.Move(_root, Path.Combine(_stage, "rolled-back"));
            }
            Directory.Move(saved, _root);
            _bundleSwapped = false;
            File.Delete(_recovery);
            return;
        }

        var failed = false;
        for (var i = _journal.Count - 1; i >= 0; i--)
        {
            var (relative, hadOld) = _journal[i];
            var target = Path.Combine(_root, relative);
            try
            {
                var saved = Path.Combine(_backup, relative);
                if (hadOld)
                {
                    Retry(() => File.Move(saved, target, true));
                }
                else if (!hadOld)
                {
                    File.Delete(target);
                }
                _journal.RemoveAt(i);
            }
            catch (Exception ex)
            {
                _log($"Could not restore {relative}: {ex.Message}");
                failed = true;
            }
        }
        if (failed)
        {
            throw new IOException($"The update could not be fully rolled back. Backup: {_backup}.");
        }
        _state?.Restore();
        _state = null;
        File.Delete(_recovery);
    }

    /// <summary>The new version is in and runs: drop the backup and the staging folder.</summary>
    public void Commit()
    {
        _journal.Clear();
        _state = null;
        _bundleSwapped = false;
        File.Delete(_recovery);
        DeleteWork();
    }

    public bool RecoveryRequired => File.Exists(_recovery);

    public void DeleteWork()
    {
        if (RecoveryRequired)
        {
            return;
        }
        var work = Path.GetDirectoryName(_stage)!;
        try
        {
            if (Directory.Exists(work))
            {
                Directory.Delete(work, true);
            }
        }
        catch (Exception ex)
        {
            // Typically this program's own previous file, still mapped while it runs; the next
            // update clears it.
            _log($"Left {work} behind: {ex.Message}");
        }
    }

    private static bool IsCore(string relative)
    {
        var first = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        return first.Equals("bin", Utils.GetPathComparison());
    }

    /// <summary>A file can stay locked for a moment after its process ends (antivirus, the indexer).</summary>
    private static void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (attempt < 5 && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(400 * attempt);
            }
        }
    }
}
