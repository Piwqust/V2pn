using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AmazTool;

/// <summary>Test the last generated profile with the files that Installer.Swap will actually keep.</summary>
internal static class UpdateProfile
{
    internal static void Validate(string installedRoot, string stagedRoot, string scratch, string core, string expectedHash)
        => Validate(installedRoot, stagedRoot, scratch, core, expectedHash, info => Run(info, TimeSpan.FromSeconds(12)));

    internal static void Validate(string installedRoot, string stagedRoot, string scratch, string core, string expectedHash,
        Action<ProcessStartInfo> check)
    {
        try
        {
            // Other cores' check commands can fetch remote providers or rules. Never run a normal startup as a fallback.
            if (core != "xray" || expectedHash.Length != 64 || !expectedHash.All(Uri.IsHexDigit))
            {
                throw new InvalidDataException();
            }

            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installedRoot));
            var stage = Path.TrimEndingDirectorySeparator(Path.GetFullPath(stagedRoot));
            scratch = Path.TrimEndingDirectorySeparator(Path.GetFullPath(scratch));
            var work = Path.Combine(root, ".v2pn-update");
            if (!string.Equals(Path.GetDirectoryName(scratch), work, Utils.GetPathComparison()) ||
                Exists(scratch, directory: true) || !Exists(root, directory: true) || !Exists(work, directory: true))
            {
                throw new InvalidDataException();
            }

            // Installer.Stage extracts one top folder under .v2pn-update/stage.
            var stageFolder = Path.Combine(work, "stage");
            if (!string.Equals(Path.GetDirectoryName(stage), stageFolder, Utils.GetPathComparison()) ||
                !Exists(stageFolder, directory: true) || !Exists(stage, directory: true))
            {
                throw new InvalidDataException();
            }

            Directory.CreateDirectory(scratch);
            try
            {
                var config = Path.Combine(scratch, "config.json");
                var exe = Path.Combine(scratch, "xray.exe");
                File.Copy(Existing(root, "binConfigs", "config.json") ?? throw new InvalidDataException(), config);
                var lists = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "geosite.dat", "geoip.dat" };
                var logs = false;
                using (var input = File.OpenRead(config))
                {
                    if (!Convert.ToHexString(SHA256.HashData(input)).Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException();
                    }
                    input.Position = 0;
                    using var document = JsonDocument.Parse(input);
                    CheckReferences(document.RootElement, lists);
                    logs = document.RootElement.TryGetProperty("log", out var log) && log.ValueKind == JsonValueKind.Object &&
                        (log.TryGetProperty("access", out _) || log.TryGetProperty("error", out _));
                }
                if (logs)
                {
                    // With the core's log switched on the config names the log files of the client in use. The check must not
                    // write there, and the log has no say in whether the profile works: this copy goes without it.
                    var copy = JsonNode.Parse(File.ReadAllText(config))!;
                    copy["log"] = new JsonObject { ["loglevel"] = "none" };
                    File.WriteAllText(config, copy.ToJsonString());
                }

                // Never use a package's default geo lists in preference to the user's Russian routing lists.
                string? Effective(params string[] parts) => Existing(root, parts) ?? Existing(stage, parts);
                File.Copy(Effective("bin", "xray", "xray.exe") ?? throw new InvalidDataException(), exe);
                foreach (var name in lists)
                {
                    if (Effective("bin", name) is { } source)
                    {
                        File.Copy(source, Path.Combine(scratch, name));
                    }
                }

                var info = new ProcessStartInfo(exe)
                {
                    WorkingDirectory = scratch,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    ArgumentList = { "run", "-test", "-c", config },
                };
                // Do not inherit XRAY_LOCATION_CONFDIR, xray.location.asset, proxy settings or credentials.
                info.Environment.Clear();
                if (Environment.GetEnvironmentVariable("SystemRoot") is { } windows)
                {
                    info.Environment["SystemRoot"] = windows;
                }
                info.Environment["XRAY_LOCATION_ASSET"] = scratch;
                info.Environment["XRAY_LOCATION_CERT"] = scratch;
                info.Environment["TEMP"] = info.Environment["TMP"] = scratch;
                check(info);
            }
            finally
            {
                // File.Copy preserves read-only attributes on Windows.
                foreach (var file in Directory.EnumerateFiles(scratch))
                {
                    if ((File.GetAttributes(file) & (FileAttributes.ReadOnly | FileAttributes.ReparsePoint)) == FileAttributes.ReadOnly)
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }
                }
                Directory.Delete(scratch, true);
            }
        }
        catch (Exception)
        {
            // InstallFlow logs exceptions. Do not retain paths, parser errors or any child process output.
            throw new InvalidDataException("Unable to validate the active profile against the proposed update.");
        }
    }

    private static bool Exists(string path, bool directory)
    {
        FileAttributes flags;
        try
        {
            flags = File.GetAttributes(path);
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
        if ((flags & FileAttributes.ReparsePoint) != 0 || flags.HasFlag(FileAttributes.Directory) != directory)
        {
            throw new InvalidDataException();
        }
        return true;
    }

    private static string? Existing(string root, params string[] parts)
    {
        var path = root;
        foreach (var part in parts)
        {
            if (!Exists(path, directory: true))
            {
                return null;
            }
            path = Path.Combine(path, part);
        }
        return Exists(path, directory: false) ? path : null;
    }

    // Brought into the sandbox: the two standard Geo files and lists of the person's own that lie beside them in bin/
    // (ext:my-lists.dat:tag). No other reference to a file is followed.
    private static void CheckReferences(JsonElement value, HashSet<string> lists, string? key = null)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var field in value.EnumerateObject())
                {
                    if (key == null && field.NameEquals("log")) continue;
                    CheckReferences(field.Value, lists, field.Name);
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                {
                    CheckReferences(item, lists, key);
                }
                break;
            case JsonValueKind.String:
                var text = value.GetString()!;
                if (text.Length != 0 && key?.EndsWith("File", StringComparison.OrdinalIgnoreCase) == true)
                {
                    throw new InvalidDataException();
                }
                if (text.StartsWith("ext:", StringComparison.OrdinalIgnoreCase) ||
                    text.StartsWith("ext-", StringComparison.OrdinalIgnoreCase) && text.Contains(':'))
                {
                    var name = text.Split(':')[1];
                    if (!name.EndsWith(".dat", StringComparison.OrdinalIgnoreCase) || name.StartsWith('.') ||
                        !name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'))
                    {
                        throw new InvalidDataException();
                    }
                    lists.Add(name);
                }
                break;
        }
    }

    internal static void Run(ProcessStartInfo info, TimeSpan timeout)
    {
        using var process = Process.Start(info) ?? throw new InvalidOperationException();
        try
        {
            // Both pipes must drain even when an invalid configuration prints more than a pipe buffer.
            Task.WhenAll(process.StandardOutput.BaseStream.CopyToAsync(Stream.Null),
                    process.StandardError.BaseStream.CopyToAsync(Stream.Null), process.WaitForExitAsync())
                .WaitAsync(timeout).GetAwaiter().GetResult();
            if (process.ExitCode != 0)
            {
                throw new InvalidDataException();
            }
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(3000);
            }
        }
    }
}
