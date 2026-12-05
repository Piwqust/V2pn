namespace ServiceLib;

/// <summary>
/// The ping runs behind the progress on screen. A run started from the server list is tracked: the progress and the
/// stop button are its. One server pinged on its own, or a test from the table, is not, and its end says nothing about
/// a tracked run still going. Used from the window's thread only.
/// </summary>
public sealed class V2pnPingRuns
{
    private int _tracked;
    private bool _stopped;

    /// <summary>A tracked run starts. True when no other one is going, so the progress starts from nothing.</summary>
    public bool Begin()
    {
        if (_tracked++ > 0)
        {
            return false;
        }
        _stopped = false;
        return true;
    }

    /// <summary>
    /// A run ended; <paramref name="stopped"/> when it did not reach every server. Null while a tracked run still goes
    /// on, and the screen stays as it is. Otherwise whether what is now on screen comes from a stopped run.
    /// </summary>
    public bool? End(bool tracked, bool stopped)
    {
        if (!tracked)
        {
            return _tracked > 0 ? null : stopped;
        }
        _stopped |= stopped;
        return --_tracked > 0 ? null : _stopped;
    }
}
