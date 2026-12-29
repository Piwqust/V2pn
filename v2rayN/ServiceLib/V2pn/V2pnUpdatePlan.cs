using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ServiceLib;

// Passed over inherited pipes only. Never put the check URL or profile identifiers on the command line.
// ProxyType is ESysProxyType as the settings store it. Wildcard: the local port itself is open to the network, which it is
// not when sharing has a port of its own.
internal sealed record V2pnUpdatePlan(bool Connected, int Port, bool Lan, bool Wildcard, int ProxyType, bool Tun,
    string CheckUrl, string Core, string ConfigHash, string ServerHash, int CorePid, long Requests)
{
    /// <summary>The core whose configuration can be tested beside the running one. For the others the trial decides alone.</summary>
    internal const string CheckedCore = "xray";
    internal const string OtherCore = "other";

    [JsonIgnore]
    public bool SystemProxy => Connected && ProxyType == 1;

    internal const string Command = "guarded-install";
    internal const string TrialVariable = "V2PN_UPDATE_TRIAL";
    internal const string Ready = "profile-checked";
    internal const string Proceed = "proceed";
    internal const string Armed = "waiting-for-exit";

    internal static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    internal static string HashId(string? id) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id ?? "")));

    internal string Encode() => JsonSerializer.Serialize(this, UpdatePlanJson.Default.V2pnUpdatePlan);

    internal static V2pnUpdatePlan Decode(string? line)
    {
        if (line is not { Length: > 0 and <= 32768 }
            || JsonSerializer.Deserialize(line, UpdatePlanJson.Default.V2pnUpdatePlan) is not { } plan
            || plan.ServerHash is not { Length: 64 } || plan.ConfigHash == null || plan.Core == null
            || plan.Connected && (plan.Port is < 1 or > 65535 || plan.CorePid <= 0 ||
                plan.Core is not (CheckedCore or OtherCore) || plan.ConfigHash.Length != 64 || string.IsNullOrWhiteSpace(plan.CheckUrl)))
        {
            throw new InvalidDataException("Invalid update plan.");
        }
        return plan;
    }
}

[JsonSerializable(typeof(V2pnUpdatePlan))]
internal partial class UpdatePlanJson : JsonSerializerContext;
