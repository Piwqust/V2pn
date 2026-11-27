namespace ServiceLib;

/// <summary>
/// V2pn: when a subscription's own update comes. v2rayN's scheduler moved the update time after every attempt, so a
/// failed one waited the whole interval (often a day) for the next, and the lists said "updated a minute ago" over
/// servers that had not come. The time now moves only when servers came (SubscriptionHandler), and a failed attempt is
/// tried again soon: after a quarter of an hour, then after an hour, then at the usual interval.
/// </summary>
public static class V2pnSubSchedule
{
    private static readonly long[] RetrySeconds = [15 * 60, 60 * 60];

    /// <summary>Whether the schedule updates <paramref name="sub"/> now.</summary>
    /// <param name="info">The last attempt, whatever started it; null before there was one.</param>
    /// <param name="scheduled">When the schedule itself last tried since V2pn started; 0 if it has not. It holds back
    /// a second try even when an attempt left no record, which would otherwise repeat every minute.</param>
    /// <param name="now">Unix seconds.</param>
    public static bool IsDue(SubItem sub, SubInfoItem? info, long scheduled, long now)
    {
        // The ones an update would skip are never due: they would be tried, and logged, every minute.
        if (sub.AutoUpdateInterval <= 0 || !sub.Enabled || !V2pnSubs.IsHttpLink(sub.Url?.Trim()))
        {
            return false;
        }
        var interval = sub.AutoUpdateInterval * 60L;
        if (scheduled > 0 && now - scheduled < Math.Min(RetrySeconds[0], interval))
        {
            return false;
        }
        if (Failed(sub, info))
        {
            var index = Math.Max(info!.FailedInRow, 1) - 1;
            var wait = index < RetrySeconds.Length ? Math.Min(RetrySeconds[index], interval) : interval;
            return now - info.LastAttemptTime >= wait;
        }
        return now - Math.Max(sub.UpdateTime, scheduled) >= interval;
    }

    // The last attempt failed, and no list has come since.
    private static bool Failed(SubItem sub, SubInfoItem? info) =>
        info is { LastAttemptTime: > 0 } && info.LastResult is not (EV2pnSubUpdateResult.Ok or EV2pnSubUpdateResult.None)
        && info.LastAttemptTime >= sub.UpdateTime;

    /// <summary>How many attempts in a row have failed once <paramref name="result"/> is the newest.</summary>
    public static int CountFailures(int before, EV2pnSubUpdateResult result) =>
        result == EV2pnSubUpdateResult.Ok ? 0 : before + 1;
}
