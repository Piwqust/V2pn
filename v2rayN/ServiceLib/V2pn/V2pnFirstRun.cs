namespace ServiceLib;

// Value 0 was the standalone welcome screen. Keep the saved indices of the optional steps.
public enum EV2pnFirstRunStep
{
    Servers = 1,
    Route,
    Mode,
    Done,
}

public static class V2pnFirstRun
{
    public static EV2pnFirstRunStep? Resume(int savedStep, bool hasServers)
    {
        if (!hasServers)
        {
            return EV2pnFirstRunStep.Servers;
        }
        // Existing installations that never needed the walkthrough still skip it.
        return savedStep is >= (int)EV2pnFirstRunStep.Servers and <= (int)EV2pnFirstRunStep.Done
            ? (EV2pnFirstRunStep)savedStep
            : null;
    }

    public static bool CanConnect(int servers, bool importing) => servers > 0 && !importing;
}
