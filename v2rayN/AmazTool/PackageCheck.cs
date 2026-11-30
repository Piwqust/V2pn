using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using ServiceLib;
using ServiceLib.Models.Dto;

namespace AmazTool;

internal static class PackageCheck
{
    /// <summary>The release keys built into this AmazTool ("|" between several).</summary>
    public static IReadOnlyList<string> Keys { get; } = (typeof(PackageCheck).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "V2pnUpdateKeys")?.Value ?? string.Empty)
        .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Checks the open package before the installer unpacks the same stream.</summary>
    public static string? Verify(Stream zip, string zipPath, string version, string? installedVersion,
        OSPlatform platform, Architecture architecture, IReadOnlyList<string> keys)
    {
        var manifestPath = Path.ChangeExtension(zipPath, ".json");
        var signaturePath = manifestPath + ".sig";
        var json = ReadSmallFile(manifestPath, V2pnManifest.MaxBytes);
        var signature = ReadSmallFile(signaturePath, 4096);
        var manifest = V2pnManifest.ReadVerified(json, signature == null ? null : Encoding.ASCII.GetString(signature), keys, out var error);
        if (manifest == null)
        {
            return error;
        }
        if (manifest.Version != version)
        {
            return $"The signed manifest is not the one of version {version}.";
        }
        if (string.IsNullOrEmpty(installedVersion) || new SemanticVersion(installedVersion).ToStandardVersionString() != installedVersion)
        {
            return "The installed V2pn version could not be determined.";
        }
        if (new SemanticVersion(manifest.Version) <= new SemanticVersion(installedVersion))
        {
            return $"V2pn {manifest.Version} is not newer than installed V2pn {installedVersion}.";
        }

        var system = platform == OSPlatform.Windows ? "windows" : platform == OSPlatform.OSX ? "macos" : null;
        var cpu = architecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            _ => null,
        };
        if (system == null || cpu == null)
        {
            return "There is no update package for this platform.";
        }
        var prefix = $"V2pn-{system}-{cpu}";
        var listed = manifest.File(prefix + "-update.zip") ?? manifest.File(prefix + ".zip");
        if (listed == null || listed.Size != zip.Length)
        {
            return "The package does not match the signed manifest for this platform.";
        }
        zip.Position = 0;
        var hash = Convert.ToHexStringLower(SHA256.HashData(zip));
        zip.Position = 0;
        return hash == listed.Sha256 ? null : "The package does not match the signed manifest for this platform.";
    }

    private static byte[]? ReadSmallFile(string path, int maxBytes)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        using var stream = File.OpenRead(path);
        var length = stream.Length;
        if (length > maxBytes)
        {
            return null;
        }
        var bytes = new byte[length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
