using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>The provider's own connection as its tab shows it: off, coming up or on. Another connection of V2pn's is "off" here.</summary>
public enum TabPhase
{
    Off,
    Wait,
    On,
}

/// <summary>The switches of the "options" block; each is one of V2pn's own settings.</summary>
public enum TabOption
{
    Vpn,
    RussiaDirect,
    ChangeFailed,
    StartWithSystem,
}

/// <param name="City">The city when V2pn knows it, else the server's name.</param>
/// <param name="Country">Its country, or nothing.</param>
/// <param name="Delay">The last ping in ms; 0 not measured, below 0 no answer.</param>
/// <param name="Load">The provider's word, 0 to 100; null without one.</param>
public sealed record TabServer(string IndexId, string City, string? Country, string? Code, MapPlace? Place, int Delay, bool Selected, bool Favorite, int? Load, IReadOnlyList<string> Purposes)
{
    /// <summary>The provider's pool the server is one of; null for a server of its own.</summary>
    public TabPool? Pool { get; init; }

    /// <summary>What its row goes by: the pool's stays while the server it stands for changes.</summary>
    public string Key => Pool?.Key ?? IndexId;
}

/// <summary>Servers that the provider numbers under one name ("AUTO · 1/54"): one row of the list (<see cref="TabServerList.Fold"/>).</summary>
/// <param name="Online">How many answered, once all were <paramref name="Measured"/>.</param>
public sealed record TabPool(string Key, int Count, int Online = 0, bool Measured = false);

/// <summary>Everything a provider's tab shows, as the window knows it now. Nothing here is of another provider or subscription.</summary>
public sealed record TabSnapshot
{
    public V2pnTabState State { get; init; } = new();

    public TabPhase Phase { get; init; }

    /// <summary>What V2pn's own header says is wrong, its longer words and the label of its button.</summary>
    public string? ProblemTitle { get; init; }

    public string? ProblemText { get; init; }

    public string? ProblemFix { get; init; }

    /// <summary>V2pn's own pill in its words, e.g. "Unprotected": what stands in the place of "Connected" while something is wrong.</summary>
    public string? Verdict { get; init; }

    public TabServer? Server { get; init; }

    public IReadOnlyList<TabServer> Servers { get; init; } = [];

    /// <summary>Where the person is, for the map; null when V2pn does not know.</summary>
    public MapPlace? Home { get; init; }

    /// <summary>The address sites see, when V2pn has asked for it.</summary>
    public string? ExitIp { get; init; }

    /// <summary>The person's own address, when they have looked it up.</summary>
    public string? HomeIp { get; init; }

    public double Down { get; init; }

    public double Up { get; init; }

    public DateTime? Since { get; init; }

    /// <summary>What the subscription's panel said last; null before it said anything.</summary>
    public SubInfoItem? Info { get; init; }

    /// <summary>The plan's name from the provider's API; null without one.</summary>
    public string? Plan { get; init; }

    /// <summary>The provider's announcement from its panel.</summary>
    public string? Announce { get; init; }

    /// <summary>The last 14 days, oldest first; empty while V2pn has nothing to count from.</summary>
    public IReadOnlyList<(DateOnly Day, long Bytes)> Usage { get; init; } = [];

    public IReadOnlySet<TabOption> On { get; init; } = new HashSet<TabOption>();

    /// <summary>A "Check" is running.</summary>
    public bool Checking { get; init; }
}

/// <summary>What a provider's tab can ask of the window. Every one is something V2pn does by itself.</summary>
public interface ITabActions
{
    void Do(V2pnTabDo what);

    /// <summary>Switches the connection off, or stops one that is coming up.</summary>
    void Stop();

    void Connect(string indexId);

    void ConnectBest();

    /// <summary>Tests these servers side by side and connects to the quickest, telling each answer (ms, below 0 for none) and who won.</summary>
    Task RaceAsync(IReadOnlyList<string> indexIds, Action<string, int> answered, Action<string> won);

    /// <summary>The person's own link of this provider as a QR code, row by row; null when there is none.</summary>
    Task<bool[,]?> QrAsync();

    /// <summary>The fastest server in a country ("nl") or for a purpose ("games").</summary>
    void ConnectIn(string place);

    void Favorite(string indexId, bool on);

    void Set(TabOption option, bool on);

    void Mail(string address);

    /// <summary>The provider's chat and nothing else: for a tile in the provider's own words, where nobody asked to report a fault.</summary>
    void OpenChat();

    /// <summary>Goes through the checks (the computer's internet, the subscription, the servers, names, sites), telling each as it passes; the number of the one that failed, or null.</summary>
    Task<int?> DiagnoseAsync(Action<int> passed);

    /// <summary>V2pn's sign-in by a code, when the provider offers it.</summary>
    bool OffersCode { get; }

    void SignInByCode();

    /// <summary>Adds the subscription behind a link of this provider; the reason it did not, or null.</summary>
    Task<string?> SignInByLinkAsync(string url);
}
