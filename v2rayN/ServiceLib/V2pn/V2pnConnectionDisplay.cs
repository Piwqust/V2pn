using System.Globalization;

namespace ServiceLib;

public enum EV2pnDisplayMode
{
    Off,
    SystemProxy,
    Pac,
    LocalPort,
    Vpn,
}

/// <summary>One view of the current probe, shared by the connection header and the tray. A server-list ping is unrelated.</summary>
public sealed record V2pnConnectionDisplay(
    EV2pnVerdictKind Kind,
    EV2pnVerdict Verdict,
    EV2pnDisplayMode Mode,
    AvailabilityCheckResult Check,
    DateTime? CheckedAt)
{
    public bool Busy => Verdict is EV2pnVerdict.Connecting or EV2pnVerdict.Reconnecting or EV2pnVerdict.Searching;

    public static V2pnConnectionDisplay Create(V2pnConnectionSnapshot snapshot, AvailabilityCheckResult check, DateTime? checkedAt)
    {
        var mode = V2pnConnectionVerdict.Protection(snapshot) switch
        {
            EV2pnProtection.Off => EV2pnDisplayMode.Off,
            EV2pnProtection.LocalOnly => EV2pnDisplayMode.LocalPort,
            _ when snapshot.EnableTun => EV2pnDisplayMode.Vpn,
            _ when snapshot.SystemProxy == ESysProxyType.Pac => EV2pnDisplayMode.Pac,
            _ => EV2pnDisplayMode.SystemProxy,
        };
        // A stopped or restarting core may still have the previous session's probe in the view model.
        if (snapshot.Core != EV2pnCoreState.Running || mode == EV2pnDisplayMode.Off || check.State != snapshot.Check)
        {
            check = AvailabilityCheckResult.Unchecked;
            snapshot = snapshot with { Check = check.State };
        }
        var (kind, verdict) = V2pnConnectionVerdict.Of(snapshot);
        return new(kind, verdict, mode, check, check.IsAvailable || check.IsFailure ? checkedAt : null);
    }

    /// <summary>Native tray tooltips have a UTF-16 length limit. Never split a flag, surrogate pair or accented letter.</summary>
    public static string SingleLine(string text, int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        var line = text.ReplaceLineEndings(" ").Replace('\t', ' ').Trim();
        if (line.Length <= limit)
        {
            return line;
        }
        var end = 0;
        while (end < limit - 1)
        {
            var next = end + StringInfo.GetNextTextElementLength(line, end);
            if (next >= limit)
            {
                break;
            }
            end = next;
        }
        return line[..end].TrimEnd() + "…";
    }
}
