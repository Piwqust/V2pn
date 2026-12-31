namespace ServiceLib.Tests.V2pn;

/// <summary>
/// The always-connected mode against a pretend V2pn in pretend time: servers die, the network goes, days pass in a second.
/// </summary>
public class V2pnAlwaysOnTests
{
    #region The pretend V2pn

    /// <summary>One thread and a clock that jumps to the next thing that waits, so a run is the same every time.</summary>
    private sealed class World : SynchronizationContext, IV2pnAlwaysOnHost
    {
        private readonly Queue<(SendOrPostCallback, object?)> _queue = new();
        private readonly PriorityQueue<TaskCompletionSource, (DateTimeOffset, int)> _timers = new();
        private int _order;

        public DateTimeOffset Now { get; private set; } = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
        public DateTimeOffset Begin { get; } = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

        public override void Post(SendOrPostCallback d, object? state) => _queue.Enqueue((d, state));

        public Task DelayAsync(TimeSpan time, CancellationToken ct)
        {
            var done = new TaskCompletionSource();
            _timers.Enqueue(done, (Now + time, _order++));
            ct.Register(() => done.TrySetCanceled(ct));
            return done.Task;
        }

        /// <summary>Lives through <paramref name="time"/> with the supervisor's loop running; <paramref name="tick"/> is told of every move of the clock.</summary>
        public void Live(TimeSpan time, Action? tick = null)
        {
            var end = Now + time;
            var previous = Current;
            SetSynchronizationContext(this);
            try
            {
                using var stop = new CancellationTokenSource();
                var loop = LoopAsync(stop.Token);
                while (true)
                {
                    while (_queue.TryDequeue(out var work))
                    {
                        work.Item1(work.Item2);
                    }
                    if (loop.IsFaulted)
                    {
                        loop.GetAwaiter().GetResult();
                    }
                    if (!_timers.TryPeek(out _, out var next) || next.Item1 > end)
                    {
                        break;
                    }
                    var timer = _timers.Dequeue();
                    if (timer.Task.IsCompleted)
                    {
                        continue;
                    }
                    Now = next.Item1;
                    tick?.Invoke();
                    timer.TrySetResult();
                }
                stop.Cancel();
                while (_queue.TryDequeue(out var work))
                {
                    work.Item1(work.Item2);
                }
                Now = end;
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }

        private async Task LoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    await DelayAsync(await Supervisor.StepAsync(ct), ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
            }
        }

        public V2pnAlwaysOnSupervisor Supervisor { get; }

        public World(params string[] servers)
        {
            Servers = servers.Select(Server).ToList();
            ServerId = Servers.FirstOrDefault()?.IndexId;
            Supervisor = new(this);
        }

        // "PL-1@a": the country, a number and the subscription.
        public static ProfileItem Server(string id) => new()
        {
            IndexId = id,
            Remarks = id,
            Subid = id.Split('@')[1],
            ConfigType = EConfigType.VLESS,
            Address = $"{id.Split('@')[0].ToLowerInvariant()}.example.net",
            Port = 443,
        };

        public List<ProfileItem> Servers { get; private set; }
        public HashSet<string> Dead { get; } = [];
        /// <summary>Answer a test and carry nothing once connected.</summary>
        public HashSet<string> Liars { get; } = [];
        public Dictionary<string, int> Ms { get; } = [];
        /// <summary>How long it takes to find the server's address, before anything can be measured.</summary>
        public Dictionary<string, TimeSpan> Late { get; } = [];
        public bool Internet { get; set; } = true;
        public bool? InternetKnown { get; set; }
        public bool CoreRuns { get; set; } = true;
        public bool CoreStuck { get; set; }
        public bool PortBusy { get; set; }
        /// <summary>The route names a list that is not there: the core takes no configuration.</summary>
        public bool ListsGone { get; set; }
        /// <summary>Whole configs that name a list nobody has: the core refuses them, and only them.</summary>
        public HashSet<string> OwnListsGone { get; } = [];
        public bool Tunnel { get; set; }
        /// <summary>The core in the tunnel was started with the names of all servers.</summary>
        public bool NamesKnown { get; set; }
        public int Repairs { get; private set; }
        public bool BusyNow { get; set; }
        public List<ProfileItem>? NextSubscription { get; set; }
        public List<string> Selected { get; } = [];
        public List<V2pnAlwaysOnPhase2> Phases { get; } = [];
        public List<V2pnAlwaysOnMove> Moves { get; } = [];
        public int Restarts { get; private set; }
        public int Probed { get; private set; }
        public int SubsUpdates { get; private set; }
        public int ProxyReleases { get; private set; }

        public readonly record struct V2pnAlwaysOnPhase2(TimeSpan At, EV2pnAlwaysOnPhase Phase);

        public V2pnAlwaysOnItem Item { get; } = new() { Enabled = true };
        public bool Wanted { get; set; } = true;
        public bool Busy => BusyNow;
        public bool Protected { get; set; }
        public string? ServerId { get; set; }
        public long Revision { get; private set; }
        public bool CoreUp => CoreRuns;
        public bool CoreStarting => false;
        public bool LocalFault => (PortBusy || ListsGone || OwnListsGone.Contains(ServerId!)) && !CoreRuns;
        public Task<bool> FaultIsServersAsync() => Task.FromResult(OwnListsGone.Contains(ServerId!));

        /// <summary>The connection carries traffic at this moment.</summary>
        public bool Carries => Wanted && CoreRuns && !CoreStuck && Internet && ServerId != null
            && !Dead.Contains(ServerId) && !Liars.Contains(ServerId) && Servers.Any(s => s.IndexId == ServerId);

        public async Task<bool> BeatAsync(CancellationToken ct)
        {
            await DelayAsync(TimeSpan.FromSeconds(Carries ? 0.1 : 6), ct);
            return Carries;
        }

        public async Task<bool> CheckAsync(CancellationToken ct)
        {
            await DelayAsync(TimeSpan.FromSeconds(Carries ? 0.2 : 10), ct);
            return Carries;
        }

        public async Task<bool?> InternetAsync(CancellationToken ct)
        {
            await DelayAsync(TimeSpan.FromSeconds(Internet ? 0.05 : 5), ct);
            return InternetKnown == null ? Internet : null;
        }

        public Task<ProfileItem?> FindAsync(string id) => Task.FromResult(Servers.FirstOrDefault(s => s.IndexId == id));

        public string? CountryOf(ProfileItem server) => server.IndexId[..2] is var c && c != "??" ? c : null;

        public Task<List<List<V2pnStandIn>>> WavesAsync(V2pnHome home, string? currentId, Func<string, bool> resting) =>
            Task.FromResult(V2pnAlwaysOnPlan.Waves(home, currentId, Servers, CountryOf, _ => false, _ => 0, resting));

        public async Task ProbeAsync(IReadOnlyList<ProfileItem> servers, Action<string, int> answered, CancellationToken ct)
        {
            Probed += servers.Count;
            await DelayAsync(TimeSpan.FromSeconds(1), ct);
            await Task.WhenAll(servers.Select(async s =>
            {
                var ms = Ms.GetValueOrDefault(s.IndexId, 100);
                var answers = Internet && !Dead.Contains(s.IndexId) && (!Tunnel || NamesKnown || Carries);
                await DelayAsync(answers ? Late.GetValueOrDefault(s.IndexId) + TimeSpan.FromMilliseconds(ms) : TimeSpan.FromSeconds(10), ct);
                if (answers)
                {
                    answered(s.IndexId, ms);
                }
            }));
        }

        /// <summary>Programs with a server of their own, and that server.</summary>
        public Dictionary<string, string> Pins { get; } = [];
        public List<V2pnRouteMove> RouteMoves { get; } = [];
        // What the running core was started with.
        private Dictionary<string, string?> _wired = [];

        public string? PinnedTo(string name) => Item.Routes?.FirstOrDefault(r => r.Key == name)?.ServerId
            ?? (Servers.Any(s => s.IndexId == Pins[name]) ? Pins[name] : null);

        public bool PinCarries(string name) => Wanted && CoreRuns && !CoreStuck && Internet && _wired.GetValueOrDefault(name) is { } id
            && !Dead.Contains(id) && !Liars.Contains(id);

        public void Wire() => _wired = Pins.Keys.ToDictionary(p => p, PinnedTo);

        /// <summary>The running core cannot take these for a single program.</summary>
        public HashSet<string> Foreign { get; } = [];
        public bool CanCarry(ProfileItem server) => !Foreign.Contains(server.IndexId);
        public Task<bool> RoutesUnknownAsync() => Task.FromResult(Pins.Count > 0 && _wired.Count == 0);

        public Task<List<V2pnOwnRoute>> RoutesAsync() => Task.FromResult(_wired.Count == 0 ? [] : Pins.Select(p => new V2pnOwnRoute(p.Key, p.Value, p.Key,
            new(Servers.Any(s => s.IndexId == p.Value) ? p.Value : null, p.Value[..2], p.Value.Split('@')[1]), PinnedTo(p.Key),
            Item.Routes?.Any(r => r.Key == p.Key) == true)).ToList());

        public async Task<bool> RouteBeatAsync(V2pnOwnRoute route, CancellationToken ct)
        {
            await DelayAsync(TimeSpan.FromSeconds(PinCarries(route.Key) ? 0.1 : 6), ct);
            return PinCarries(route.Key);
        }

        public Task StandInAsync(V2pnOwnRoute route, string? serverId)
        {
            V2pnOwnRoutes.Keep(Item, route, serverId);
            return Task.CompletedTask;
        }

        public void RouteMoved(V2pnRouteMove move) => RouteMoves.Add(move);

        public bool Flaky(string id) => false;

        public async Task<bool> SwitchAsync(string id, CancellationToken ct)
        {
            Selected.Add(id);
            ServerId = id;
            return await StartAsync(ct);
        }

        public async Task<bool> RestartAsync(CancellationToken ct)
        {
            Restarts++;
            return await StartAsync(ct);
        }

        private async Task<bool> StartAsync(CancellationToken ct)
        {
            Revision++;
            await DelayAsync(TimeSpan.FromSeconds(1), ct);
            CoreRuns = !PortBusy && !ListsGone && !OwnListsGone.Contains(ServerId!);
            NamesKnown = true;
            Wire();
            CoreStuck = false;
            await DelayAsync(TimeSpan.FromSeconds(Carries ? 0.2 : 10), ct);
            return Carries;
        }

        /// <summary>The person picks a server in the window.</summary>
        public void Pick(string id)
        {
            ServerId = id;
            Revision++;
        }

        public async Task<bool> RepairAsync(CancellationToken ct)
        {
            if (!ListsGone)
            {
                return false;
            }
            Repairs++;
            await DelayAsync(TimeSpan.FromSeconds(30), ct);
            // The first download does not succeed.
            ListsGone = Repairs < 2;
            return !ListsGone;
        }

        public async Task<bool> RefreshSubscriptionsAsync(CancellationToken ct)
        {
            SubsUpdates++;
            await DelayAsync(TimeSpan.FromSeconds(20), ct);
            if (NextSubscription == null)
            {
                return false;
            }
            Servers = NextSubscription;
            NextSubscription = null;
            return true;
        }

        public Task<bool> TryBypassAsync(CancellationToken ct) => Task.FromResult(false);

        public Task HoldProxyAsync() => Task.CompletedTask;

        public Task ReleaseProxyAsync()
        {
            ProxyReleases++;
            return Task.CompletedTask;
        }

        public Task SaveAsync() => Task.CompletedTask;

        public void Say(V2pnAlwaysOnStatus status)
        {
            if (Phases.LastOrDefault().Phase != status.Phase || Phases.Count == 0)
            {
                Phases.Add(new(Now - Begin, status.Phase));
            }
        }

        public void Moved(V2pnAlwaysOnMove move) => Moves.Add(move);

        public void Log(string message)
        {
        }
    }

    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    /// <summary>How long the world was without a connection, looked at with every move of the clock.</summary>
    private sealed class Outages(World world)
    {
        private DateTimeOffset? _since;
        public TimeSpan Longest { get; private set; }
        public TimeSpan Total { get; private set; }

        /// <summary>Of this pinned program, not of the connection as a whole.</summary>
        public string? Pin { get; init; }

        public void Look()
        {
            if (!(Pin == null ? world.Carries : world.PinCarries(Pin)))
            {
                _since ??= world.Now;
            }
            else if (_since is { } since)
            {
                var length = world.Now - since;
                Total += length;
                Longest = length > Longest ? length : Longest;
                _since = null;
            }
        }
    }

    #endregion The pretend V2pn

    [Test]
    public async Task AConnectionThatWorks_IsOnlyWatched()
    {
        var world = new World("PL-1@a", "PL-2@a", "DE-1@a");
        world.Live(TimeSpan.FromHours(6));

        await world.Selected.Count.Should().BeEqualTo(0);
        await world.Restarts.Should().BeEqualTo(0);
        await world.Probed.Should().BeEqualTo(0);
        await world.Item.HomeId.Should().BeEqualTo("PL-1@a");
        await world.Item.HomeCountry.Should().BeEqualTo("PL");
    }

    [Test]
    public async Task ADeadServer_IsReplacedFromItsCountry_EvenByASlowerOne_WithinAMinute()
    {
        var world = new World("PL-1@a", "DE-1@a", "PL-2@a");
        world.Ms["PL-2@a"] = 900;
        world.Ms["DE-1@a"] = 20;
        world.Live(Minute);
        world.Dead.Add("PL-1@a");
        var outages = new Outages(world);
        world.Live(10 * Minute, outages.Look);

        await world.ServerId.Should().BeEqualTo("PL-2@a");
        await outages.Longest.Should().BeLessThan(Minute);
        await world.Moves.Count.Should().BeEqualTo(1);
        await world.Item.StandInId.Should().BeEqualTo("PL-2@a");
        await world.Item.HomeId.Should().BeEqualTo("PL-1@a");
        await (world.Item.DownSeconds is > 0 and < 60).Should().BeTrue();
    }

    [Test]
    public async Task AWholeCountryGone_AnotherCountryIsTaken_OfTheSameSubscriptionFirst()
    {
        var world = new World("PL-1@a", "PL-2@a", "PL-3@b", "FI-1@b", "DE-1@a");
        world.Ms["FI-1@b"] = 30;
        world.Live(Minute);
        world.Dead.UnionWith(["PL-1@a", "PL-2@a", "PL-3@b"]);
        var outages = new Outages(world);
        world.Live(5 * Minute, outages.Look);

        await world.ServerId.Should().BeEqualTo("DE-1@a");
        await outages.Longest.Should().BeLessThan(Minute);
    }

    [Test]
    public async Task ASubscriptionThatEnded_IsLeftForAnother()
    {
        var world = new World([.. Enumerable.Range(1, 60).Select(i => $"PL-{i}@a"), "NL-1@b"]);
        world.Live(Minute);
        world.Dead.UnionWith(world.Servers.Where(s => s.Subid == "a").Select(s => s.IndexId));
        var outages = new Outages(world);
        world.Live(5 * Minute, outages.Look);

        await world.ServerId.Should().BeEqualTo("NL-1@b");
        await outages.Longest.Should().BeLessThan(Minute);
    }

    [Test]
    public async Task ARussianServer_IsTakenLast_AndLeftAsSoonAsAnyOtherAnswers()
    {
        var world = new World("PL-1@a", "RU-1@a", "DE-1@b");
        world.Ms["RU-1@a"] = 5;
        world.Live(Minute);
        world.Dead.UnionWith(["PL-1@a", "DE-1@b"]);
        world.Live(5 * Minute);
        await world.ServerId.Should().BeEqualTo("RU-1@a");

        world.Dead.Remove("DE-1@b");
        world.Live(TimeSpan.FromMinutes(30));
        await world.ServerId.Should().BeEqualTo("DE-1@b");
    }

    [Test]
    public async Task WithoutInternet_NoServerIsBlamed_AndTheSameOneGoesOn()
    {
        var world = new World("PL-1@a", "DE-1@a");
        world.Live(Minute);
        world.Internet = false;
        world.Live(TimeSpan.FromHours(5));
        await world.Phases[^1].Phase.Should().BeEqualTo(EV2pnAlwaysOnPhase.NoInternet);
        await world.Probed.Should().BeEqualTo(0);

        world.Internet = true;
        var outages = new Outages(world);
        world.Live(5 * Minute, outages.Look);
        await world.ServerId.Should().BeEqualTo("PL-1@a");
        await world.Selected.Count.Should().BeEqualTo(0);
        await world.Phases[^1].Phase.Should().BeEqualTo(EV2pnAlwaysOnPhase.Watching);
    }

    [Test]
    public async Task InVpnMode_WhereTheInternetCannotBeAsked_TheSearchGoesOnAndEndsHome()
    {
        var world = new World("PL-1@a", "DE-1@a") { InternetKnown = false };
        world.Live(Minute);
        world.Internet = false;
        world.Live(TimeSpan.FromHours(1));
        world.Internet = true;
        world.Live(5 * Minute);

        await world.Carries.Should().BeTrue();
        await world.ServerId.Should().BeEqualTo("PL-1@a");
    }

    [Test]
    public async Task NothingAnswersForHours_ItNeverGivesUp_AndTakesTheFirstThatComesBack()
    {
        var world = new World("PL-1@a", "PL-2@a", "DE-1@a", "FI-1@b");
        world.Live(Minute);
        world.Dead.UnionWith(world.Servers.Select(s => s.IndexId));
        world.Live(TimeSpan.FromHours(9));
        await world.Wanted.Should().BeTrue();
        await (world.SubsUpdates is >= 20 and <= 40).Should().BeTrue();

        world.Dead.Remove("FI-1@b");
        var outages = new Outages(world);
        world.Live(5 * Minute, outages.Look);
        await world.ServerId.Should().BeEqualTo("FI-1@b");
        await outages.Longest.Should().BeLessThan(2 * Minute);
    }

    [Test]
    public async Task AnUpdatedSubscription_BringsTheServersThatWork()
    {
        var world = new World("PL-1@a");
        world.Live(Minute);
        world.Dead.Add("PL-1@a");
        world.NextSubscription = [World.Server("PL-1@a"), World.Server("PL-9@a")];
        world.Live(3 * Minute);

        await world.ServerId.Should().BeEqualTo("PL-9@a");
        await world.Carries.Should().BeTrue();
    }

    [Test]
    public async Task AStuckCore_IsRestarted_AndTheServerStays()
    {
        var world = new World("PL-1@a", "PL-2@a");
        world.Live(Minute);
        world.CoreStuck = true;
        world.Live(3 * Minute);

        await world.ServerId.Should().BeEqualTo("PL-1@a");
        await world.Restarts.Should().BeEqualTo(1);
        await world.Selected.Count.Should().BeEqualTo(0);
        await world.Carries.Should().BeTrue();
    }

    [Test]
    public async Task ACoreThatIsGone_IsStarted_EvenWhenNoServerAnswers()
    {
        var world = new World("PL-1@a");
        world.Live(Minute);
        world.Dead.Add("PL-1@a");
        world.CoreRuns = false;
        world.Live(3 * Minute);

        // What the rules send directly works through it.
        await world.CoreRuns.Should().BeTrue();
        await world.ProxyReleases.Should().BeEqualTo(0);
    }

    [Test]
    public async Task ABusyPort_IsWaitedFor_WithoutHoppingBetweenServers_AndProgramsAreLetOutMeanwhile()
    {
        var world = new World("PL-1@a", "PL-2@a", "DE-1@a");
        world.Live(Minute);
        world.PortBusy = true;
        world.CoreRuns = false;
        world.Live(10 * Minute);
        await world.Selected.Count.Should().BeEqualTo(0);
        await world.ProxyReleases.Should().BeEqualTo(1);

        world.PortBusy = false;
        world.Live(2 * Minute);
        await world.Carries.Should().BeTrue();
        await world.ServerId.Should().BeEqualTo("PL-1@a");
    }

    [Test]
    public async Task MissingRuleLists_AreDownloaded_AndNoServerIsBlamed()
    {
        var world = new World("PL-1@a", "PL-2@a", "DE-1@a");
        world.Live(Minute);
        world.ListsGone = true;
        world.CoreRuns = false;
        world.Live(TimeSpan.FromMinutes(25));

        await world.Repairs.Should().BeEqualTo(2);
        await world.Selected.Count.Should().BeEqualTo(0);
        await world.Carries.Should().BeTrue();
        await world.ServerId.Should().BeEqualTo("PL-1@a");
    }

    [Test]
    public async Task AQuestionLeftOnTheScreen_HoldsTheModeForMinutes_NotForDays()
    {
        var world = new World("PL-1@a", "PL-2@a");
        world.Live(Minute);
        world.BusyNow = true;
        world.Dead.Add("PL-1@a");
        world.Live(4 * Minute);
        await world.Selected.Count.Should().BeEqualTo(0);
        world.Live(3 * Minute);
        await world.ServerId.Should().BeEqualTo("PL-2@a");
    }

    [Test]
    public async Task GoingBackByHand_EndsTheStandIn()
    {
        var world = new World("PL-1@a", "DE-1@a");
        world.Live(Minute);
        world.Dead.Add("PL-1@a");
        world.Live(3 * Minute);
        await world.Item.StandInId.Should().BeEqualTo("DE-1@a");
        world.Dead.Clear();
        world.Pick("PL-1@a");
        world.Live(Minute);
        await string.IsNullOrEmpty(world.Item.StandInId).Should().BeTrue();
        await world.Item.HomeId.Should().BeEqualTo("PL-1@a");
    }

    [Test]
    public async Task AServerThatAnswersATestButNotAConnection_IsPassedOver()
    {
        var world = new World("PL-1@a", "PL-2@a", "PL-3@a");
        world.Ms["PL-2@a"] = 10;
        world.Liars.Add("PL-2@a");
        world.Live(Minute);
        world.Dead.Add("PL-1@a");
        world.Live(5 * Minute);

        await world.ServerId.Should().BeEqualTo("PL-3@a");
        await string.Join(' ', world.Selected).Should().BeEqualTo("PL-2@a PL-3@a");
    }

    [Test]
    public async Task AServerThatKeepsFalling_IsLeft_ThoughItAnswersInBetween()
    {
        var world = new World("PL-1@a", "PL-2@a");
        world.Live(Minute);
        // Silent until the search begins, then back, and silent again a minute later.
        DateTimeOffset? falls = world.Now;
        world.Live(TimeSpan.FromMinutes(20), () =>
        {
            if (falls is { } at && world.Now >= at)
            {
                falls = null;
                world.Dead.Add("PL-1@a");
            }
            else if (falls == null && world.Phases[^1].Phase == EV2pnAlwaysOnPhase.Searching)
            {
                world.Dead.Remove("PL-1@a");
                falls = world.Now + Minute;
            }
        });

        await world.ServerId.Should().BeEqualTo("PL-2@a");
        await world.Selected.Count.Should().BeEqualTo(1);
    }

    [Test]
    public async Task ThePersonsChoice_IsNeverOverruled_AndBecomesHome()
    {
        var world = new World("PL-1@a", "PL-2@a", "DE-1@a", "DE-2@a");
        world.Live(Minute);
        // The new choice does not work either: its own country is searched then, not the one the person has left.
        world.Dead.UnionWith(["PL-1@a", "DE-1@a"]);
        // In the middle of the search.
        var picked = false;
        world.Live(5 * Minute, () =>
        {
            if (!picked && world.Phases[^1].Phase == EV2pnAlwaysOnPhase.Searching)
            {
                picked = true;
                world.Pick("DE-1@a");
            }
        });

        await picked.Should().BeTrue();
        await string.Join(' ', world.Selected).Should().BeEqualTo("DE-2@a");
        await world.Item.HomeCountry.Should().BeEqualTo("DE");
        // The old country answering again is no reason to leave the new choice.
        world.Dead.Clear();
        world.Live(TimeSpan.FromHours(3));
        await world.ServerId.Should().BeEqualTo("DE-2@a");
    }

    [Test]
    public async Task Disconnected_NothingHappens()
    {
        var world = new World("PL-1@a", "PL-2@a") { Wanted = false };
        world.Dead.Add("PL-1@a");
        world.Live(TimeSpan.FromHours(1));

        await world.Selected.Count.Should().BeEqualTo(0);
        await world.Phases.Count.Should().BeEqualTo(1);
        await world.Phases[0].Phase.Should().BeEqualTo(EV2pnAlwaysOnPhase.Off);
    }

    [Test]
    public async Task WhileACommandWaits_ItStandsAside()
    {
        var world = new World("PL-1@a", "PL-2@a") { BusyNow = true };
        world.Dead.Add("PL-1@a");
        world.Live(4 * Minute);
        await world.Selected.Count.Should().BeEqualTo(0);

        world.BusyNow = false;
        world.Live(2 * Minute);
        await world.ServerId.Should().BeEqualTo("PL-2@a");
    }

    [Test]
    public async Task TheCountryComesBack_V2pnReturns_ButNotAtTheFirstSign()
    {
        var world = new World("PL-1@a", "PL-2@a", "DE-1@a");
        world.Live(Minute);
        world.Dead.UnionWith(["PL-1@a", "PL-2@a"]);
        world.Live(5 * Minute);
        await world.ServerId.Should().BeEqualTo("DE-1@a");

        world.Dead.Remove("PL-1@a");
        world.Live(6 * Minute);
        await world.ServerId.Should().BeEqualTo("DE-1@a");
        var outages = new Outages(world);
        world.Live(TimeSpan.FromMinutes(20), outages.Look);
        await world.ServerId.Should().BeEqualTo("PL-1@a");
        await world.Moves[^1].Home.Should().BeTrue();
        await string.IsNullOrEmpty(world.Item.StandInId).Should().BeTrue();
        await outages.Longest.Should().BeLessThan(TimeSpan.FromSeconds(3));
    }

    [Test]
    public async Task ReturningIsNotDone_WhenTurnedOff_OrWhileWorkIsProtected_OrWithinTheCountry()
    {
        foreach (var protect in new[] { true, false })
        {
            var world = new World("PL-1@a", "DE-1@a") { Protected = protect };
            world.Item.ReturnHome = protect;
            world.Live(Minute);
            world.Dead.Add("PL-1@a");
            world.Live(5 * Minute);
            world.Dead.Clear();
            world.Live(TimeSpan.FromHours(4));
            await world.ServerId.Should().BeEqualTo("DE-1@a");
        }
        var same = new World("PL-1@a", "PL-2@a");
        same.Live(Minute);
        same.Dead.Add("PL-1@a");
        same.Live(5 * Minute);
        same.Dead.Clear();
        same.Live(TimeSpan.FromHours(4));
        await same.ServerId.Should().BeEqualTo("PL-2@a");
    }

    [Test]
    public async Task AReturnThatFails_GoesBackToTheServerThatWorked()
    {
        var world = new World("PL-1@a", "DE-1@a", "FI-1@a");
        world.Live(Minute);
        world.Dead.Add("PL-1@a");
        world.Live(5 * Minute);
        await world.ServerId.Should().BeEqualTo("DE-1@a");

        world.Dead.Clear();
        world.Liars.Add("PL-1@a");
        var outages = new Outages(world);
        world.Live(TimeSpan.FromMinutes(50), outages.Look);
        await world.ServerId.Should().BeEqualTo("DE-1@a");
        await world.Carries.Should().BeTrue();
        await outages.Longest.Should().BeLessThan(Minute);
    }

    [Test]
    public async Task ARecordReplacedByAnUpdate_IsNotTakenForAChoice()
    {
        var world = new World("PL-1@a", "DE-1@a");
        world.Live(Minute);
        // The subscription came without the server in use, and V2pn took the first one there is.
        world.Servers.RemoveAll(s => s.IndexId == "PL-1@a");
        world.Servers.Add(World.Server("PL-7@a"));
        world.Pick("DE-1@a");
        world.Live(Minute);
        await world.Item.HomeCountry.Should().BeEqualTo("PL");

        world.Live(TimeSpan.FromMinutes(30));
        await world.ServerId.Should().BeEqualTo("PL-7@a");
    }

    [Test]
    public async Task FourDaysAlone_WithServersDyingAtRandom_NeverLongWithoutAConnection()
    {
        var random = new Random(20261231);
        var ids = (from country in new[] { "PL", "DE", "FI", "NL", "EE", "SE" }
                   from number in Enumerable.Range(1, 5)
                   from sub in new[] { "a", "b" }
                   select $"{country}-{number}@{sub}").ToArray();
        var world = new World(ids);
        var outages = new Outages(world);
        var next = world.Now;
        world.Live(TimeSpan.FromDays(4), () =>
        {
            if (world.Now >= next)
            {
                // Every twenty minutes: a third of the servers dead, sometimes a whole subscription or a country with them.
                next = world.Now + TimeSpan.FromMinutes(20);
                world.Dead.Clear();
                world.Dead.UnionWith(ids.Where(_ => random.Next(3) == 0));
                if (random.Next(4) == 0)
                {
                    var sub = random.Next(2) == 0 ? "a" : "b";
                    world.Dead.UnionWith(ids.Where(i => i.EndsWith('@' + sub)));
                }
                if (random.Next(3) == 0 && world.ServerId is { } id)
                {
                    world.Dead.UnionWith(ids.Where(i => i.StartsWith(id[..2])));
                }
                world.CoreStuck = random.Next(5) == 0;
            }
            outages.Look();
        });

        await outages.Longest.Should().BeLessThan(TimeSpan.FromSeconds(75));
        await (outages.Total / TimeSpan.FromDays(4)).Should().BeLessThan(0.03);
        await world.Carries.Should().BeTrue();
    }

    #region The order of servers

    private static List<List<V2pnStandIn>> Waves(IEnumerable<ProfileItem> all, string home, string? current = null, Dictionary<string, int>? delays = null) =>
        V2pnAlwaysOnPlan.Waves(new(home, home[..2], home.Split('@')[1]), current ?? home, all, s => s.IndexId[..2], _ => false,
            id => delays?.GetValueOrDefault(id) ?? 0, _ => false);

    [Test]
    public async Task TheFirstWave_HasTheWholeWorldInIt_AndEveryServerIsAskedOnce()
    {
        var ids = Enumerable.Range(1, 50).Select(i => $"PL-{i}@a").Concat(["DE-1@a", "DE-2@a", "FI-1@b", "SE-1@b"]).ToList();
        var waves = Waves(ids.Select(World.Server), "PL-7@a");

        await waves[0].Count.Should().BeEqualTo(V2pnAlwaysOnPlan.WaveSize);
        await waves[0][0].Server.IndexId.Should().BeEqualTo("PL-7@a");
        foreach (var other in new[] { "DE-1@a", "FI-1@b", "SE-1@b" })
        {
            await waves[0].Any(s => s.Server.IndexId == other).Should().BeTrue();
        }
        var all = waves.SelectMany(w => w).Select(s => s.Server.IndexId).ToList();
        await all.Count.Should().BeEqualTo(ids.Count);
        await all.Distinct().Count().Should().BeEqualTo(ids.Count);
    }

    [Test]
    public async Task ServersThatAnsweredLast_GoFirst_AndOnesThatDidNot_Last()
    {
        var waves = Waves(new[] { "PL-1@a", "PL-2@a", "PL-3@a", "PL-4@a" }.Select(World.Server), "PL-1@a",
            delays: new() { ["PL-2@a"] = -1, ["PL-4@a"] = 40 });
        await string.Join(' ', waves[0].Select(s => s.Server.IndexId)).Should().BeEqualTo("PL-1@a PL-4@a PL-3@a PL-2@a");
    }

    [Test]
    public async Task NoticesGroupsAndLocalProxies_AreNoServers()
    {
        ProfileItem Odd(Action<ProfileItem> change)
        {
            var item = World.Server("PL-5@a");
            change(item);
            return item;
        }
        await V2pnAlwaysOnPlan.Usable(Odd(_ => { }), null, null).Should().BeTrue();
        await V2pnAlwaysOnPlan.Usable(Odd(p => p.Address = ""), null, null).Should().BeFalse();
        await V2pnAlwaysOnPlan.Usable(Odd(p => p.Port = 0), null, null).Should().BeFalse();
        await V2pnAlwaysOnPlan.Usable(Odd(p => p.Address = "127.0.0.1"), null, null).Should().BeFalse();
        await V2pnAlwaysOnPlan.Usable(Odd(p => p.Address = "0.0.0.0"), null, null).Should().BeFalse();
        await V2pnAlwaysOnPlan.Usable(Odd(p => p.Address = "localhost"), null, null).Should().BeFalse();
        await V2pnAlwaysOnPlan.Usable(Odd(p => p.ConfigType = EConfigType.PolicyGroup), null, null).Should().BeFalse();
        // The person's own choice is tried whatever it is.
        await V2pnAlwaysOnPlan.Usable(Odd(p => p.ConfigType = EConfigType.PolicyGroup), "PL-5@a", null).Should().BeTrue();
    }

    #endregion The order of servers

    #region The rest of V2pn

    [Test]
    public async Task TheOrdinarySwitching_LeavesTheConnectionToTheMode()
    {
        var config = new Config { UiItem = new() };
        await V2pnAutoSwitch.MayAct(config, commandWaiting: false).Should().BeTrue();
        V2pnAlwaysOn.Set(config, true, DateTimeOffset.UtcNow);
        await V2pnAutoSwitch.MayAct(config, commandWaiting: false).Should().BeFalse();
    }

    [Test]
    public async Task TurningTheModeOn_StartsItsBooksAnew()
    {
        var config = new Config { V2pnAlwaysOnItem = new() { HomeId = "old", StandInId = "x", Switches = 7, DownSeconds = 70 } };
        V2pnAlwaysOn.Set(config, true, DateTimeOffset.FromUnixTimeSeconds(1000));
        var item = config.V2pnAlwaysOnItem!;
        await (item is { Enabled: true, HomeId: null, StandInId: null, Switches: 0, DownSeconds: 0, Since: 1000 }).Should().BeTrue();
    }

    [Test]
    public async Task InVpnMode_ServersThatCannotBeFoundThroughTheDeadOne_AreFoundOnceTheTunnelIsRenewed()
    {
        // The mode was turned on over a tunnel that knows only its own server's name.
        var world = new World("PL-1@a", "PL-2@a", "DE-1@b") { Tunnel = true, InternetKnown = false };
        world.Live(Minute);
        world.Dead.Add("PL-1@a");
        var outages = new Outages(world);
        world.Live(5 * Minute, outages.Look);

        await world.ServerId.Should().BeEqualTo("PL-2@a");
        await outages.Longest.Should().BeLessThan(TimeSpan.FromSeconds(90));
        await world.Restarts.Should().BeEqualTo(1);
    }

    [Test]
    [Arguments(true, "PL-2@a")]
    [Arguments(false, "DE-1@a")]
    public async Task InVpnMode_AServerOfTheSameCountryGetsMoreTimeToAnswer(bool tunnel, string taken)
    {
        var world = new World("PL-1@a", "PL-2@a", "DE-1@a") { Tunnel = tunnel, NamesKnown = true };
        world.Live(Minute);
        world.Late["PL-2@a"] = TimeSpan.FromSeconds(6);
        world.Dead.Add("PL-1@a");
        world.Live(Minute);
        await world.ServerId.Should().BeEqualTo(taken);
    }

    [Test]
    public async Task AHomeThatPassesTestsAndFallsAgain_IsLeftAloneLongerEachTime()
    {
        var world = new World("PL-1@a", "DE-1@a");
        world.Live(Minute);
        // It works for five minutes after every connection and then dies; tests of it always succeed a little later.
        var since = world.Now;
        var was = world.ServerId;
        world.Live(TimeSpan.FromHours(12), () =>
        {
            if (world.ServerId != was)
            {
                (was, since) = (world.ServerId, world.Now);
            }
            var lies = world.ServerId == "PL-1@a" && world.Now - since > 5 * Minute;
            if (lies)
            {
                world.Dead.Add("PL-1@a");
            }
            else if (world.ServerId != "PL-1@a")
            {
                world.Dead.Remove("PL-1@a");
            }
        });

        // Every quarter of an hour would be about forty returns.
        await (world.Moves.Count(m => m.Home) is >= 3 and <= 9).Should().BeTrue();
    }

    [Test]
    public async Task AListThatOnlyThisServerNames_DoesNotHoldTheSearch()
    {
        var world = new World("PL-1@a", "PL-2@a", "DE-1@b");
        world.OwnListsGone.Add("PL-1@a");
        world.Live(Minute / 2);
        world.CoreRuns = false;
        var outages = new Outages(world);
        world.Live(5 * Minute, outages.Look);

        await world.ServerId.Should().BeEqualTo("PL-2@a");
        await outages.Longest.Should().BeLessThan(2 * Minute);
    }

    #region Programs with a server of their own

    private static World WithClaude(params string[] servers)
    {
        var world = new World(servers) { Pins = { ["Claude"] = "DE-1@a" } };
        world.Wire();
        world.Live(Minute);
        return world;
    }

    [Test]
    public async Task APinnedProgram_GetsAnotherServerOfItsCountry_AndTheConnectionStaysWhereItIs()
    {
        var world = WithClaude("PL-1@a", "PL-2@a", "DE-1@a", "DE-2@b");
        world.Ms["DE-2@b"] = 600;
        world.Live(TimeSpan.FromHours(3));
        await world.Restarts.Should().BeEqualTo(0);

        world.Dead.Add("DE-1@a");
        var claude = new Outages(world) { Pin = "Claude" };
        var all = new Outages(world);
        world.Live(10 * Minute, () =>
        {
            claude.Look();
            all.Look();
        });

        await world.PinnedTo("Claude").Should().BeEqualTo("DE-2@b");
        await claude.Longest.Should().BeLessThan(75 * Minute / 60);
        await world.ServerId.Should().BeEqualTo("PL-1@a");
        await all.Longest.Should().BeLessThan(TimeSpan.FromSeconds(3));
        await world.Restarts.Should().BeEqualTo(1);
        await (world.RouteMoves is [{ Name: "Claude", Home: false, From.IndexId: "DE-1@a", To.IndexId: "DE-2@b" }]).Should().BeTrue();
        await world.Moves.Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task APinnedProgramWhoseCountryIsGone_GoesAbroadButNotToRussia_AndComesBack()
    {
        var world = WithClaude("PL-1@a", "RU-1@a", "DE-1@a", "DE-2@b", "FI-1@b");
        world.Ms["RU-1@a"] = 5;
        world.Dead.UnionWith(["DE-1@a", "DE-2@b"]);
        var claude = new Outages(world) { Pin = "Claude" };
        world.Live(5 * Minute, claude.Look);
        await (world.PinnedTo("Claude") is "PL-1@a" or "FI-1@b").Should().BeTrue();
        await claude.Longest.Should().BeLessThan(90 * Minute / 60);

        world.Dead.Remove("DE-1@a");
        world.Live(TimeSpan.FromMinutes(40));
        await world.PinnedTo("Claude").Should().BeEqualTo("DE-1@a");
        await (world.Item.Routes == null).Should().BeTrue();
        await world.RouteMoves[^1].Home.Should().BeTrue();
        await world.ServerId.Should().BeEqualTo("PL-1@a");
    }

    [Test]
    public async Task APinnedServerThatIsNotInTheListAnyMore_IsReplacedFromItsCountry()
    {
        var world = new World("PL-1@a", "US-2@a", "DE-1@a") { Pins = { ["Gemini"] = "US-1@a" } };
        world.Wire();
        world.Live(2 * Minute);
        await world.PinnedTo("Gemini").Should().BeEqualTo("US-2@a");
        await world.PinCarries("Gemini").Should().BeTrue();
    }

    [Test]
    public async Task TheConnectionAndAPinnedProgramFallTogether_BothComeBack()
    {
        var world = WithClaude("PL-1@a", "PL-2@a", "DE-1@a", "DE-2@b");
        world.Dead.UnionWith(["PL-1@a", "DE-1@a"]);
        var claude = new Outages(world) { Pin = "Claude" };
        var all = new Outages(world);
        world.Live(10 * Minute, () =>
        {
            claude.Look();
            all.Look();
        });
        await world.ServerId.Should().BeEqualTo("PL-2@a");
        await world.PinnedTo("Claude").Should().BeEqualTo("DE-2@b");
        await all.Longest.Should().BeLessThan(Minute);
        await claude.Longest.Should().BeLessThan(2 * Minute);
    }

    [Test]
    public async Task APinnedProgramNothingWorksFor_DoesNotTearTheConnectionAllTheTime()
    {
        var world = WithClaude("PL-1@a", "DE-1@a", "DE-2@a", "DE-3@b", "FI-1@b");
        // Everything answers a test, nothing carries the program.
        world.Dead.Add("DE-1@a");
        world.Liars.UnionWith(["DE-2@a", "DE-3@b", "FI-1@b"]);
        var all = new Outages(world);
        world.Live(TimeSpan.FromHours(6), all.Look);

        // The selected server itself is the last to be tried, and it works.
        await world.PinnedTo("Claude").Should().BeEqualTo("PL-1@a");
        await world.Restarts.Should().BeLessThan(12);
        await all.Longest.Should().BeLessThan(TimeSpan.FromSeconds(3));
    }

    [Test]
    public async Task APinnedServerThatComesAndGoes_DoesNotTearEverythingEveryMinute_AndIsLeft()
    {
        var world = WithClaude("PL-1@a", "DE-1@a", "DE-2@b");
        world.Ms["DE-2@b"] = 900;
        // Silent for twenty seconds of every minute.
        world.Live(TimeSpan.FromHours(4), () =>
        {
            if (world.Now.Second < 20)
            {
                world.Dead.Add("DE-1@a");
            }
            else
            {
                world.Dead.Remove("DE-1@a");
            }
        });
        await world.PinnedTo("Claude").Should().BeEqualTo("DE-2@b");
        await world.Restarts.Should().BeLessThan(4);
    }

    [Test]
    public async Task AServerTheRunningCoreDoesNotKnow_IsNotTakenForAPinnedProgram()
    {
        var world = WithClaude("PL-1@a", "DE-1@a", "DE-2@b", "DE-3@b");
        world.Foreign.Add("DE-2@b");
        world.Ms["DE-3@b"] = 900;
        world.Dead.Add("DE-1@a");
        world.Live(2 * Minute);
        await world.PinnedTo("Claude").Should().BeEqualTo("DE-3@b");

        var xhttp = World.Server("DE-2@b");
        xhttp.Network = nameof(ETransport.xhttp);
        xhttp.Password = "6f1c2f0e-3f43-4d0c-9d57-3a4f9b7d2c11";
        await V2pnOwnRoutes.CanCarry(xhttp, ECoreType.Xray, helper: false).Should().BeTrue();
        await V2pnOwnRoutes.CanCarry(xhttp, ECoreType.Xray, helper: true).Should().BeFalse();
        await V2pnOwnRoutes.CanCarry(xhttp, ECoreType.sing_box, helper: false).Should().BeFalse();
        await V2pnOwnRoutes.CanCarry(new() { IndexId = "1", ConfigType = EConfigType.Custom, Address = "a.json" }, ECoreType.Xray, false).Should().BeFalse();
    }

    [Test]
    public async Task ACoreStartedBeforeTheMode_IsStartedAgainOnce_SoThatPinsAreWatched()
    {
        var world = new World("PL-1@a", "DE-1@a", "DE-2@b") { Pins = { ["Claude"] = "DE-1@a" }, Protected = true };
        world.Live(TimeSpan.FromHours(1));
        await world.Restarts.Should().BeEqualTo(0);
        world.Protected = false;
        world.Live(TimeSpan.FromHours(1));
        await world.Restarts.Should().BeEqualTo(1);
        world.Dead.Add("DE-1@a");
        world.Live(2 * Minute);
        await world.PinnedTo("Claude").Should().BeEqualTo("DE-2@b");
    }

    [Test]
    public async Task WhileWorkIsProtected_APinnedProgramIsNotMoved()
    {
        var world = WithClaude("PL-1@a", "DE-1@a", "DE-2@b");
        world.Protected = true;
        world.Dead.Add("DE-1@a");
        world.Live(TimeSpan.FromHours(1));
        await world.Restarts.Should().BeEqualTo(0);
        world.Protected = false;
        world.Live(2 * Minute);
        await world.PinnedTo("Claude").Should().BeEqualTo("DE-2@b");
    }

    [Test]
    public async Task AStandIn_CountsOnlyWhileTheModeIsOn_AndOnlyForTheServerItReplaced()
    {
        var item = new V2pnAlwaysOnItem { Enabled = true };
        var route = new V2pnOwnRoute("pin:1", "s1|Germany", "Claude", new("s1", "DE", "a"), "s1", false);
        V2pnOwnRoutes.Keep(item, route, "s2");
        await (V2pnOwnRoutes.Kept(item, "pin:1", "s1|Germany")?.ServerId).Should().BeEqualTo("s2");
        // The person pinned it to another server meanwhile.
        await (V2pnOwnRoutes.Kept(item, "pin:1", "s3|Austria") == null).Should().BeTrue();
        V2pnOwnRoutes.Keep(item, route, null);
        await (item.Routes == null).Should().BeTrue();

        V2pnOwnRoutes.Keep(item, route, "s2");
        var config = new Config { V2pnAlwaysOnItem = item };
        V2pnAlwaysOn.Set(config, false, DateTimeOffset.Now);
        await (item.Routes == null).Should().BeTrue();
    }

    #endregion Programs with a server of their own

    [Test]
    public async Task OnlyAnAnswerNobodyOnTheWayCanFake_ProvesAConnection()
    {
        await V2pnAlwaysOn.CheckUrls.All(u => u.StartsWith("https://", StringComparison.Ordinal)).Should().BeTrue();

        const string https = "https://www.google.com/generate_204";
        var good = new AvailabilityCheckResult(AvailabilityState.Available, 40);
        await (V2pnAlwaysOn.Proves(good, https) == true).Should().BeTrue();
        await (V2pnAlwaysOn.Proves(good, "http://www.msftconnecttest.com/connecttest.txt") == null).Should().BeTrue();
        // The first site was silent and the second one, maybe over plain HTTP, answered.
        await (V2pnAlwaysOn.Proves(good with { CheckUrlFailed = true }, https) == null).Should().BeTrue();
        await (V2pnAlwaysOn.Proves(new(AvailabilityState.Redirected), https) == null).Should().BeTrue();
        await (V2pnAlwaysOn.Proves(new(AvailabilityState.TlsFailed), https) == null).Should().BeTrue();
        await (V2pnAlwaysOn.Proves(new(AvailabilityState.NoResponse), https) == false).Should().BeTrue();
    }

    [Test]
    public async Task InVpnMode_TheNamesOfAllServersAndSubscriptions_AreAskedPastTheServer()
    {
        List<ProfileItem> servers = [World.Server("PL-1@a"), World.Server("DE-1@b"), World.Server("FI-1@b"), World.Server("SE-1@b")];
        servers[2].Address = "203.0.113.7";
        servers[3].ConfigType = EConfigType.Custom;
        servers[3].Address = "whole.json";
        List<SubItem> subs = [new() { Id = "a", Url = "https://sub.example.org/x?y=1", MoreUrl = "https://two.example.org/z, https://sub.example.org/q" },
            new() { Id = "b", Url = "https://off.example.org/x", Enabled = false }, new() { Id = "c", Url = "" }];

        await string.Join(' ', V2pnAlwaysOn.Names(servers, subs)).Should()
            .BeEqualTo("pl-1.example.net de-1.example.net sub.example.org two.example.org");
    }

    [Test]
    public async Task TheVerdict_IsTheSearch_NotTheFailureItIsCuring()
    {
        var failed = new V2pnConnectionSnapshot(true, false, ESysProxyType.ForcedChange, EV2pnCoreState.Failed, EV2pnFailure.StartFailed, true,
            AvailabilityState.Unchecked);
        await V2pnConnectionVerdict.Of(failed).Verdict.Should().BeEqualTo(EV2pnVerdict.KillSwitch);
        foreach (var phase in new[] { EV2pnAlwaysOnPhase.Searching, EV2pnAlwaysOnPhase.Switching, EV2pnAlwaysOnPhase.Waiting })
        {
            await V2pnConnectionVerdict.Of(failed with { AlwaysOn = phase }).Verdict.Should().BeEqualTo(EV2pnVerdict.Searching);
        }
        await V2pnConnectionVerdict.Of(failed with { AlwaysOn = EV2pnAlwaysOnPhase.NoInternet }).Verdict.Should().BeEqualTo(EV2pnVerdict.NoInternet);
        // Off is off, whatever the mode was doing a moment ago.
        await V2pnConnectionVerdict.Of(failed with { AlwaysOn = EV2pnAlwaysOnPhase.Searching, SystemProxy = ESysProxyType.ForcedClear, Failure = EV2pnFailure.None })
            .Verdict.Should().BeEqualTo(EV2pnVerdict.Off);
    }

    [Test]
    public async Task AProxyChangedByAnotherProgram_IsSeen()
    {
        await SysProxyHandler.ProxyTaken(true, "127.0.0.1:10808", "127.0.0.1:10808").Should().BeFalse();
        await SysProxyHandler.ProxyTaken(false, "127.0.0.1:10808", "127.0.0.1:10808").Should().BeTrue();
        await SysProxyHandler.ProxyTaken(true, "127.0.0.1:7890", "127.0.0.1:10808").Should().BeTrue();
        await SysProxyHandler.ProxyTaken(true, null, "127.0.0.1:10808").Should().BeTrue();
    }

    [Test]
    public async Task OnlyAV2pnThatNobodyClosed_IsStartedAgain()
    {
        var alive = DateTimeOffset.Now;
        var boot = alive - TimeSpan.FromDays(1);
        bool Revive(V2pnRunTrail.RunState state, bool guard = true, bool running = false, DateTimeOffset? started = null, DateTimeOffset? now = null) =>
            V2pnRunTrail.EndedByAccident(guard, state, alive, running, started ?? boot, now ?? alive + TimeSpan.FromMinutes(1));

        await Revive(V2pnRunTrail.RunState.Running).Should().BeTrue();
        await Revive(V2pnRunTrail.RunState.Crashed).Should().BeTrue();
        await Revive(V2pnRunTrail.RunState.Running, running: true).Should().BeFalse();
        await Revive(V2pnRunTrail.RunState.Closed).Should().BeFalse();
        await Revive(V2pnRunTrail.RunState.Exiting).Should().BeFalse();
        await Revive(V2pnRunTrail.RunState.Running, guard: false).Should().BeFalse();
        // Windows restarted: it had closed V2pn, not the person.
        await Revive(V2pnRunTrail.RunState.Closed, started: alive + TimeSpan.FromMinutes(1)).Should().BeTrue();
        // Windows is shutting down: not into the middle of that. Still there some minutes later: the shutdown was called off.
        await Revive(V2pnRunTrail.RunState.WindowsEnding).Should().BeFalse();
        await Revive(V2pnRunTrail.RunState.WindowsEnding, now: alive + TimeSpan.FromMinutes(3)).Should().BeTrue();
        await Revive(V2pnRunTrail.RunState.Closed, now: alive + TimeSpan.FromHours(9)).Should().BeFalse();
    }

    [Test]
    public async Task BeforeLeaving_WhatCannotBeCountedOn_IsNamed()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_798_000_000);
        List<V2pnReadiness> Look(IEnumerable<string> servers, Config? config = null, bool? signsIn = true, params SubInfoItem[] about) =>
            V2pnAlwaysOnReadiness.Look(config ?? new() { RoutingBasicItem = new() }, servers.Select(World.Server).ToList(), s => s.IndexId[..2],
                [new() { Id = "a", Enabled = true }, new() { Id = "b", Enabled = true }, new() { Id = "off", Enabled = false }],
                id => about.FirstOrDefault(i => i.Id == id), s => s.Id, now, signsIn, group => group.IndexId == "GROUP" ? [World.Server("DE-1@b"), World.Server("PL-1@a")] : []);
        static string Bad(List<V2pnReadiness> found) => string.Join(' ', found.Where(r => !r.Good).Select(r => r.What + (r.Name == null ? "" : ":" + r.Name)));

        var good = Look(["PL-1@a", "PL-2@a", "DE-1@b"]);
        await Bad(good).Should().BeEqualTo("");
        await (good[0] is { What: EV2pnReadiness.Spares, Servers: 3, Countries: 2, Subscriptions: 2 }).Should().BeTrue();
        await Bad(Look(["PL-1@a"])).Should().BeEqualTo("NoSpares");
        await Bad(Look(["PL-1@a", "PL-2@a"])).Should().BeEqualTo("OneSubscription OneCountry");
        await Bad(Look(["PL-1@a", "DE-1@b"], signsIn: false)).Should().BeEqualTo("SignIn");

        await Bad(Look(["PL-1@a", "DE-1@b"], null, true,
            new SubInfoItem { Id = "a", HasUserInfo = true, Expire = now.AddDays(3).ToUnixTimeSeconds() },
            new SubInfoItem { Id = "b", HasUserInfo = true, Expire = now.AddDays(90).ToUnixTimeSeconds(), Total = 100, Download = 95 },
            new SubInfoItem { Id = "off", HasUserInfo = true, Expire = 1 })).Should().BeEqualTo("SubscriptionEnds:a SubscriptionTraffic:b");

        var pinned = new Config { RoutingBasicItem = new() { V2pnPins = [new() { Id = "1", Name = "Gemini", ServerId = "DE-1@b", Sites = ["gemini.google.com"] }] } };
        await Bad(Look(["PL-1@a", "DE-1@b"], pinned)).Should().BeEqualTo("PinnedAlone:Gemini");
        await Bad(Look(["PL-1@a", "DE-1@b", "DE-2@a"], pinned)).Should().BeEqualTo("");
        await Bad(Look(["PL-1@a", "FI-1@b"], pinned)).Should().BeEqualTo("PinnedToNothing:Gemini");
    }

    [Test]
    public async Task TheTask_IsThisCopys_AndIsWrittenAgainWhenItIsNot()
    {
        const string exe = @"C:\Users\A & B\V2pn\V2pn.exe";
        foreach (var admin in new[] { true, false })
        {
            // A checkout on Windows may give the source, and so the text in it, other line ends.
            var xml = V2pnRevive.TaskXml(exe, admin).ReplaceLineEndings("\n");
            var task = System.Xml.Linq.XDocument.Parse(xml[(xml.IndexOf("?>", StringComparison.Ordinal) + 2)..]);
            await task.Descendants().First(e => e.Name.LocalName == "Command").Value.Should().BeEqualTo(exe);
            await xml.Contains(admin ? "HighestAvailable" : "LeastPrivilege").Should().BeTrue();
            await V2pnRevive.IsCurrent(xml, exe, admin).Should().BeTrue();
            await V2pnRevive.IsCurrent(xml, @"C:\Other\V2pn.exe", admin).Should().BeFalse();
            // V2pn was restarted as administrator: it has to come back as one. The other way round the task may stay.
            await V2pnRevive.IsCurrent(xml, exe, !admin).Should().BeEqualTo(admin);
            // Held back during an update that did not end well.
            var held = xml.Replace("<Enabled>true</Enabled>\n    <ExecutionTimeLimit>", "<Enabled>false</Enabled>\n    <ExecutionTimeLimit>");
            await (held == xml).Should().BeFalse();
            await V2pnRevive.IsCurrent(held, exe, admin).Should().BeFalse();
        }
    }

    #endregion The rest of V2pn
}
