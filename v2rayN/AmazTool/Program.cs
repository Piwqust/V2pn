namespace AmazTool;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            // If no arguments are provided, display usage guidelines and exit
            if (args.Length == 0)
            {
                ShowHelp();
                return;
            }

            if (OperatingSystem.IsWindows() && args[0] == "guard-running")
            {
                Environment.ExitCode = 1;
                if (args.Length != 3 || !int.TryParse(args[1], out var activePid) || activePid <= 0)
                {
                    Console.WriteLine("guard-running <V2pn PID> <signed pending zip>");
                    return;
                }
                InstallFlow.FromRunningClient(activePid, args[2]);
                return;
            }

            if (OperatingSystem.IsWindows() && args[0] == ServiceLib.V2pnUpdatePlan.Command)
            {
                if (args.Length != 3 || !int.TryParse(args[2], out var owner) || owner <= 0) return;
                // Reserve stdout for the private handshake, including when a framework-dependent build logs.
                var reply = Console.Out;
                Console.SetOut(TextWriter.Null);
                InstallFlow.Run(args[1], owner, reply: reply);
                return;
            }

            // Log all arguments for debugging purposes
            foreach (var arg in args)
            {
                Console.WriteLine(arg);
            }

            // Parse command based on first argument
            switch (args[0].ToLowerInvariant())
            {
                case "rebootas":
                    // Handle application restart
                    HandleRebootAsync();
                    break;

                // V2pn: "install <package> <pid of the V2pn that asked> [--root <the app's folder or bundle>]".
                case "install" when args.Length >= 2:
                    InstallFlow.Run(args[1], args.Length > 2 && int.TryParse(args[2], out var pid) ? pid : null, RootArgument(args));
                    break;

                case "help":
                case "--help":
                case "-h":
                case "/?":
                    // Display help information
                    ShowHelp();
                    break;

                default:
                    // Default behavior: handle as upgrade data
                    // Maintain backward compatibility with existing usage pattern
                    var argData = Uri.UnescapeDataString(string.Join(" ", args));
                    // V2pn: the staged install with rollback replaces v2rayN's unpack-in-place.
                    InstallFlow.Run(argData, null);
                    break;
            }
        }
        catch (Exception ex)
        {
            // Global exception handling
            // V2pn: started without a console, so there is no key to wait for.
            Console.WriteLine($"An error occurred: {ex.Message}");
        }
    }

    /// <summary>
    /// V2pn: the app to replace, when this program does not run from inside it. A Mac's V2pn starts a copy of its
    /// updater from outside the bundle (V2pnAppUpdater.PrepareUpdater) and names the bundle here.
    /// </summary>
    internal static string? RootArgument(string[] args)
    {
        var at = Array.IndexOf(args, "--root");
        return at >= 0 && at + 1 < args.Length && args[at + 1].Length > 0 ? args[at + 1] : null;
    }

    /// <summary>
    /// Display help information and usage guidelines
    /// </summary>
    private static void ShowHelp()
    {
        Console.WriteLine(Resx.Resource.Guidelines);
        Console.WriteLine("Available commands:");
        Console.WriteLine("  rebootas             - Restart the application");
        Console.WriteLine("  help                 - Display this help information");
        Thread.Sleep(5000);
    }

    /// <summary>
    /// Handle application restart
    /// </summary>
    private static void HandleRebootAsync()
    {
        Console.WriteLine("Restarting application...");
        Thread.Sleep(1000);
        Utils.StartV2RayN();
    }

    /// <summary>
    /// Handle application upgrade with the provided data
    /// </summary>
    /// <param name="upgradeData">Data for the upgrade process</param>
    private static void HandleUpgrade(string upgradeData)
    {
        Console.WriteLine("Upgrading application...");
        UpgradeApp.Upgrade(upgradeData);
    }
}
