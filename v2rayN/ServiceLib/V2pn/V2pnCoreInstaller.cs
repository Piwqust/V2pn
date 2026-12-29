using System.Formats.Tar;
using System.IO.Compression;

namespace ServiceLib;

/// <summary>Installs one digest-verified desktop core. No directory from the archive is ever created or removed.</summary>
internal static class V2pnCoreInstaller
{
    private const long MaxBytes = 512L * 1024 * 1024;
    private const int MaxEntries = 4096;

    public static void Install(ECoreType type, string archive, string directory, IReadOnlyList<string> executableNames)
    {
        if (executableNames.Count == 0 || new FileInfo(archive).Length is <= 0 or > MaxBytes)
        {
            throw new InvalidDataException(ResUI.OperationFailed);
        }

        // CoreInfoManager looks up the first name present. Writing a lower-priority alias leaves the old core active.
        var executable = executableNames.FirstOrDefault(name => File.Exists(Path.Combine(directory, name))) ?? executableNames[^1];
        var staged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        long expanded = 0;
        var count = 0;

        void Stage(string path, Stream? source, long length)
        {
            var parts = path.Replace('\\', '/').Split('/');
            if (parts[0].Length == 0 || parts.Contains("..") || path.Contains(':')
                || ++count > MaxEntries || length < 0 || length > MaxBytes - expanded)
            {
                throw new InvalidDataException(ResUI.OperationFailed);
            }
            expanded += length;
            var name = parts[^1];
            var target = executableNames.Contains(name, StringComparer.OrdinalIgnoreCase) ? executable : type switch
            {
                ECoreType.Xray when name.Equals("wintun.dll", StringComparison.OrdinalIgnoreCase) => "wintun.dll",
                ECoreType.sing_box when name.Equals("libcronet.dll", StringComparison.OrdinalIgnoreCase) => "libcronet.dll",
                ECoreType.sing_box when name.Equals("libcronet.so", StringComparison.Ordinal) => "libcronet.so",
                _ => null,
            };
            if (target == null)
            {
                return;
            }
            if (source == null || length == 0 || staged.ContainsKey(target))
            {
                throw new InvalidDataException(ResUI.OperationFailed);
            }
            var temp = Path.Combine(directory, $".v2pn-{Guid.NewGuid():N}.new");
            using var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            staged.Add(target, temp);
            var buffer = new byte[81920];
            int read;
            while ((read = source.Read(buffer)) > 0)
            {
                if (output.Position + read > length)
                {
                    throw new InvalidDataException(ResUI.OperationFailed);
                }
                output.Write(buffer, 0, read);
            }
            if (output.Position != length)
            {
                throw new InvalidDataException(ResUI.OperationFailed);
            }
        }

        try
        {
            if (archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var zip = ZipFile.OpenRead(archive);
                foreach (var entry in zip.Entries)
                {
                    if (entry.Name.Length == 0)
                    {
                        continue;
                    }
                    if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                    {
                        throw new InvalidDataException(ResUI.OperationFailed);
                    }
                    using var data = entry.Open();
                    Stage(entry.FullName, data, entry.Length);
                }
            }
            else if (type == ECoreType.sing_box && archive.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
            {
                using var file = File.OpenRead(archive);
                using var gzip = new GZipStream(file, CompressionMode.Decompress);
                using var reader = new TarReader(gzip);
                while (reader.GetNextEntry() is { } entry)
                {
                    if (entry.EntryType == TarEntryType.Directory)
                    {
                        continue;
                    }
                    if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
                    {
                        throw new InvalidDataException(ResUI.OperationFailed);
                    }
                    Stage(entry.Name, entry.DataStream, entry.Length);
                }
            }
            else if (type == ECoreType.mihomo && archive.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
                && !archive.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
            {
                using var file = File.OpenRead(archive);
                // A plain gzip contains one binary. Check its uncompressed size against ISIZE in the trailer.
                file.Seek(-sizeof(uint), SeekOrigin.End);
                using var trailer = new BinaryReader(file);
                var size = trailer.ReadUInt32();
                file.Position = 0;
                using var gzip = new GZipStream(file, CompressionMode.Decompress);
                Stage(executable, gzip, size);
            }

            if (!staged.TryGetValue(executable, out var binary) || (Utils.IsNonWindows() && !Utils.SetUnixFileMode(binary)))
            {
                throw new InvalidDataException(ResUI.OperationFailed);
            }
            Commit(directory, staged);
        }
        finally
        {
            foreach (var temp in staged.Values)
            {
                TryDelete(temp);
            }
        }
    }

    private static void Commit(string directory, Dictionary<string, string> staged)
    {
        var installed = new Stack<(string Target, string? Backup)>();
        try
        {
            foreach (var (name, temp) in staged)
            {
                var target = Path.Combine(directory, name);
                if (new FileInfo(target).LinkTarget != null)
                {
                    throw new IOException(ResUI.OperationFailed);
                }
                var backup = File.Exists(target) ? temp + ".old" : null;
                if (backup != null)
                {
                    File.Copy(target, backup);
                }
                try
                {
                    Replace(temp, target, backup != null);
                }
                catch
                {
                    TryDelete(backup);
                    throw;
                }
                installed.Push((target, backup));
            }
        }
        catch
        {
            foreach (var (target, backup) in installed)
            {
                if (backup == null)
                {
                    File.Delete(target);
                }
                else
                {
                    File.Move(backup, target, overwrite: true);
                }
            }
            throw;
        }
        foreach (var (_, backup) in installed)
        {
            TryDelete(backup);
        }
    }

    // The core has just stopped: a virus scanner or the indexer may hold its file for a moment longer.
    private static void Replace(string temp, string target, bool overwrite)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temp, target, overwrite);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 6 && File.Exists(temp))
            {
                Thread.Sleep(400);
            }
        }
    }

    private static void TryDelete(string? path)
    {
        try
        {
            if (path != null)
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logging.SaveLog(nameof(V2pnCoreInstaller), ex);
        }
    }
}
