namespace ServiceLib;

/// <summary>
/// How an attempt to start the connection's cores ended. It used to end in nothing: the caller looked at whether the
/// main core was alive, so a config that was not built (the old core stayed up) and a helper core that did not start
/// (the main one was up) both passed for a started connection, and the screen showed settings that were not running.
/// </summary>
public enum EV2pnCoreLoad
{
    /// <summary>Everything the configuration needs is running: the main core and, when the mode asks for one, its helper.</summary>
    Started,

    /// <summary>The config for the chosen server could not be made; no core was stopped or started for it.</summary>
    ConfigFailed,

    /// <summary>Something still answers on the local port after the old core was stopped.</summary>
    PortBusy,

    /// <summary>The main core did not start, or exited at once.</summary>
    MainFailed,

    /// <summary>The main core runs, but the helper core of the mode (the tunnel's) did not.</summary>
    HelperFailed,
}
