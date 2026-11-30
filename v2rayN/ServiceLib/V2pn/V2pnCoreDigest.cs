namespace ServiceLib;

/// <summary>
/// Checks a core update against V2pn's signed core digest index or the digest of the exact asset in GitHub's API.
/// </summary>
public static class V2pnCoreDigest
{
    private const string IndexName = "core-digests.json";
    private static readonly Regex AssetUrl = new(@"^https://github\.com/([^/]+)/([^/]+)/releases/download/([^/]+)/([^/?#]+)$", RegexOptions.IgnoreCase);

    /// <summary>The API address of the release a download URL belongs to, and the file's name; null when it is not a GitHub release file.</summary>
    public static (string ApiUrl, string Asset)? Locate(string? url)
    {
        var m = AssetUrl.Match(url?.Trim() ?? string.Empty);
        return m.Success
            ? ($"https://api.github.com/repos/{m.Groups[1].Value}/{m.Groups[2].Value}/releases/tags/{Uri.EscapeDataString(Uri.UnescapeDataString(m.Groups[3].Value))}",
               Uri.UnescapeDataString(m.Groups[4].Value))
            : null;
    }

    /// <summary>The SHA-256 GitHub gives for <paramref name="asset"/> in a release's API answer, lower case; null when absent.</summary>
    public static string? DigestIn(string? releaseJson, string asset)
    {
        try
        {
            if (JsonNode.Parse(releaseJson ?? string.Empty)?["assets"] is not JsonArray assets)
            {
                return null;
            }
            var digest = assets.OfType<JsonObject>()
                .FirstOrDefault(a => a["name"]?.GetValue<string>() == asset)?["digest"]?.GetValue<string>();
            return digest is { } d && d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                   && IsDigest(d[7..])
                ? d[7..].ToLowerInvariant()
                : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    internal static string? SignedDigestIn(byte[]? json, string? signature, IReadOnlyList<string> keys, string url)
    {
        if (json is not { Length: > 0 and <= V2pnManifest.MaxBytes } || !V2pnManifest.VerifySignature(json, signature, keys))
        {
            return null;
        }
        try
        {
            using var index = JsonDocument.Parse(json);
            if (index.RootElement.ValueKind != JsonValueKind.Object
                || !index.RootElement.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            string? digest = null;
            foreach (var file in files.EnumerateArray())
            {
                if (file.ValueKind != JsonValueKind.Object || !file.TryGetProperty("url", out var asset)
                    || asset.ValueKind != JsonValueKind.String || !asset.ValueEquals(url))
                {
                    continue;
                }
                if (digest != null || !file.TryGetProperty("sha256", out var hash) || hash.ValueKind != JsonValueKind.String
                    || !IsDigest(hash.GetString()))
                {
                    return null;
                }
                digest = hash.GetString()!.ToLowerInvariant();
            }
            return digest;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The trusted SHA-256 for the exact asset URL, or null when neither source supplies one.</summary>
    public static async Task<string?> ExpectedAsync(string? url, CancellationToken cancellationToken)
    {
        if (Locate(url) is not { } where)
        {
            return null;
        }
        var proxy = await V2pnHttp.LocalProxyAsync(cancellationToken);
        IWebProxy?[] routes = proxy == null ? [null] : [null, proxy];
        if (V2pnInfo.UpdateKeys.Count > 0)
        {
            foreach (var source in V2pnInfo.UpdateSources)
            {
                var indexUrl = $"{source}/latest/download/{IndexName}";
                foreach (var route in routes)
                {
                    var index = await V2pnHttp.GetAsync(indexUrl, route, V2pnManifest.MaxBytes, cancellationToken, limits: V2pnHttp.Quick);
                    if (index.NotFound)
                    {
                        break;
                    }
                    if (!index.Ok)
                    {
                        continue;
                    }
                    var signature = await V2pnHttp.GetAsync(indexUrl + V2pnInfo.SignatureSuffix, route, 4096, cancellationToken, limits: V2pnHttp.Quick);
                    if (signature.Ok && SignedDigestIn(index.Body, Encoding.ASCII.GetString(signature.Body!), V2pnInfo.UpdateKeys, url!) is { } signed)
                    {
                        return signed;
                    }
                }
            }
        }
        foreach (var route in routes)
        {
            var answer = await V2pnHttp.GetAsync(where.ApiUrl, route, 4 * 1024 * 1024, cancellationToken, limits: V2pnHttp.Quick);
            if (answer.Ok && DigestIn(Encoding.UTF8.GetString(answer.Body!), where.Asset) is { } digest)
            {
                return digest;
            }
        }
        return null;
    }

    private static bool IsDigest(string? digest) => digest is { Length: 64 } && digest.All(Uri.IsHexDigit);

    public static bool Matches(string path, string? expected) =>
        IsDigest(expected) && File.Exists(path) && V2pnGeoMirror.Sha256(path).Equals(expected, StringComparison.OrdinalIgnoreCase);
}
