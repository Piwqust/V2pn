using System.Net;
using ServiceLib.Handler;
using ServiceLib.Models.Dto;
using ServiceLib.Tests.CoreConfig;

namespace ServiceLib.Tests.V2pn;

public class V2pnAvailabilityTests
{
    private const string StandardUrl = "https://www.google.com/generate_204";
    private const string CustomUrl = "https://check.example/path";

    [Test]
    [Arguments(StandardUrl, 204, AvailabilityState.Available)]
    [Arguments(StandardUrl, 200, AvailabilityState.UnexpectedStatus)]
    [Arguments(CustomUrl, 200, AvailabilityState.Available)]
    [Arguments(CustomUrl, 500, AvailabilityState.UnexpectedStatus)]
    [Arguments(StandardUrl, 302, AvailabilityState.Redirected)]
    public async Task ProbeRequiresTheExpectedResponse(string url, int status, AvailabilityState expected)
    {
        using var client = new HttpClient(new ProbeHandler(_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status))));
        var result = await ConnectionHandler.ProbeHttpAsync(client, url, TimeSpan.FromSeconds(2));

        await result.State.Should().BeEqualTo(expected);
        await (result.Time > 0).Should().BeEqualTo(expected == AvailabilityState.Available);
        if (result.IsFailure)
        {
            await result.HttpStatus.Should().BeEqualTo(status);
            await result.CanSearchForReplacement.Should().BeFalse();
        }
    }

    [Test]
    public async Task DeadlineIsReportedSeparatelyFromAnHttpError()
    {
        using var client = new HttpClient(new ProbeHandler(async token =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }));
        var result = await ConnectionHandler.ProbeHttpAsync(client, StandardUrl, TimeSpan.FromMilliseconds(35));

        await result.State.Should().BeEqualTo(AvailabilityState.TimedOut);
        await result.CanSearchForReplacement.Should().BeTrue();
    }

    private sealed class ProbeHandler(Func<CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(cancellationToken);
    }

    [Test]
    public async Task GatewayErrorFollowedByTlsFailureDoesNotRetryTheFallback()
    {
        var calls = 0;
        using var client = new HttpClient(new ServiceLib.Helper.HttpClientHelper.DualHandlerFallbackHandler(
            new ProbeHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))),
            new ProbeHandler(_ =>
            {
                calls++;
                return Task.FromException<HttpResponseMessage>(new HttpRequestException(HttpRequestError.SecureConnectionError));
            })));
        var result = await ConnectionHandler.ProbeHttpAsync(client, StandardUrl, TimeSpan.FromSeconds(2));
        await result.State.Should().BeEqualTo(AvailabilityState.TlsFailed);
        await calls.Should().BeEqualTo(1);
    }

    [Test]
    public async Task CertificateErrorsDoNotSuggestAnotherServerOrRevealTheHost()
    {
        var error = new HttpRequestException("private.test/key",
            new System.Security.Authentication.AuthenticationException("certificate for private.test"));
        using var client = new HttpClient(new ProbeHandler(_ => Task.FromException<HttpResponseMessage>(error)));
        var result = await ConnectionHandler.ProbeHttpAsync(client, StandardUrl, TimeSpan.FromSeconds(2));
        await result.State.Should().BeEqualTo(AvailabilityState.TlsFailed);
        await result.IsFailure.Should().BeTrue();
        await result.CanSearchForReplacement.Should().BeFalse();
        await V2pnNetworkIssue.CheckMessage(result)!.Should().Contain("TLS");
        await V2pnNetworkIssue.CheckMessage(result)!.Should().NotContain("private.test");
    }

    [Test]
    public async Task WrappedFailuresUseTypedTransportEvidence()
    {
        await V2pnNetworkIssue.Detail(new IOException("secret", new TimeoutException())).Should().BeEqualTo("timeout");
        await V2pnNetworkIssue.Detail(new HttpRequestException(HttpRequestError.SecureConnectionError)).Should().BeEqualTo("tls");
        await V2pnNetworkIssue.Detail(new HttpRequestException(HttpRequestError.NameResolutionError)).Should().BeEqualTo("dns");
        await V2pnNetworkIssue.Detail(new IOException("timeout TLS private.test")).Should().BeNull();
    }

    // What .NET throws when a core takes the local connection and drops it because its server does not answer (seen with
    // Xray 26.12.22, sing-box 1.14.12: SecureConnectionError > IOException [> SocketException]).
    private static HttpRequestException BrokenHandshake(bool reset) => new(HttpRequestError.SecureConnectionError, "ssl",
        new IOException("eof", reset ? new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionReset) : null));

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ADeadServerBehindARunningCoreIsNotATlsFault(bool reset)
    {
        using var client = new HttpClient(new ProbeHandler(_ => Task.FromException<HttpResponseMessage>(BrokenHandshake(reset))));
        var result = await ConnectionHandler.CheckWithFallbackAsync(
            url => ConnectionHandler.ProbeHttpAsync(client, url, TimeSpan.FromSeconds(2)), StandardUrl);

        await result.State.Should().BeEqualTo(AvailabilityState.NoResponse);
        await result.CanSearchForReplacement.Should().BeTrue();
        var tracker = new V2pnAutoSwitch();
        await tracker.OnResult(true, true, "one", result, DateTime.UtcNow).Should().BeEqualTo(EV2pnAutoAction.RecheckSoon);
        await tracker.OnResult(true, true, "one", result, DateTime.UtcNow).Should().BeEqualTo(EV2pnAutoAction.Search);
    }
}

public class V2pnAvailabilityProbeConfigTests
{
    private static readonly AvailabilityProbeEndpoint Probe = new(43210, "secret");

    [Test]
    public async Task XrayRoutesTheProbeInboundAheadOfTheRules()
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.Xray);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var node = CoreConfigTestFactory.CreateVmessNode(ECoreType.Xray);
        var context = CoreConfigTestFactory.CreateContext(config, node, ECoreType.Xray) with { AvailabilityProbe = Probe };

        var result = new CoreConfigV2rayService(context).GenerateClientConfigContent();

        await result.Success.Should().BeTrue();
        var cfg = JsonUtils.Deserialize<V2rayConfig>(result.Data!.ToString())!;
        var inbound = cfg.inbounds.Single(i => i.tag == AvailabilityProbeEndpoint.Tag);
        await inbound.listen.Should().BeEqualTo(Global.Loopback);
        await inbound.port.Should().BeEqualTo(Probe.Port);
        await inbound.settings!.auth.Should().BeEqualTo("password");
        await inbound.settings.accounts!.Single().pass.Should().BeEqualTo(Probe.Password);
        var first = cfg.routing.rules.First();
        await first.inboundTag!.Single().Should().BeEqualTo(AvailabilityProbeEndpoint.Tag);
        await first.outboundTag.Should().BeEqualTo(Global.ProxyTag);
    }

    [Test]
    public async Task SingboxRoutesTheProbeInboundAheadOfTheRules()
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.sing_box);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var node = CoreConfigTestFactory.CreateSocksNode(ECoreType.sing_box);
        var context = CoreConfigTestFactory.CreateContext(config, node, ECoreType.sing_box) with { AvailabilityProbe = Probe };

        var result = new CoreConfigSingboxService(context).GenerateClientConfigContent();

        await result.Success.Should().BeTrue().Because($"ret msg: {result.Msg}");
        var cfg = JsonUtils.Deserialize<SingboxConfig>(result.Data!.ToString())!;
        var inbound = cfg.inbounds.Single(i => i.tag == AvailabilityProbeEndpoint.Tag);
        await inbound.listen.Should().BeEqualTo(Global.Loopback);
        await inbound.listen_port.Should().BeEqualTo(Probe.Port);
        await inbound.users.Single().password.Should().BeEqualTo(Probe.Password);
        var first = cfg.route.rules.First();
        await first.inbound!.Single().Should().BeEqualTo(AvailabilityProbeEndpoint.Tag);
        await first.outbound.Should().BeEqualTo(Global.ProxyTag);
    }

    /// <summary>A pinned program's server is asked for by its own name on the same port (V2pnOwnRoutes).</summary>
    [Test]
    [Arguments(ECoreType.Xray)]
    [Arguments(ECoreType.sing_box)]
    public async Task APinnedServerIsAskedForByItsOwnName(ECoreType core)
    {
        var config = CoreConfigTestFactory.CreateConfig(core);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var pinned = CoreConfigTestFactory.CreateSocksNode(core, "pinned", "Pinned server");
        pinned.Address = "203.0.113.9";
        var context = CoreConfigTestFactory.CreateContext(config, CoreConfigTestFactory.CreateSocksNode(core), core) with
        {
            AvailabilityProbe = Probe with { Routes = new Dictionary<string, string> { ["v2pn-pin:pinned"] = "route0", ["v2pn-pin:gone"] = "route1" } },
        };
        context.AllProxiesMap["remark:v2pn-pin:pinned"] = pinned;

        if (core == ECoreType.Xray)
        {
            var cfg = JsonUtils.Deserialize<V2rayConfig>(new CoreConfigV2rayService(context).GenerateClientConfigContent().Data!.ToString())!;
            var names = cfg.inbounds.Single(i => i.tag == AvailabilityProbeEndpoint.Tag).settings!.accounts!.Select(a => a.user);
            await string.Join(' ', names).Should().BeEqualTo("probe route0");
            var rule = cfg.routing.rules[0];
            await rule.user!.Single().Should().BeEqualTo("route0");
            await rule.inboundTag!.Single().Should().BeEqualTo(AvailabilityProbeEndpoint.Tag);
            await cfg.outbounds.Any(o => o.tag == rule.outboundTag && JsonUtils.Serialize(o).Contains("203.0.113.9")).Should().BeTrue();
            await (cfg.routing.rules[1] is { user: null, outboundTag: Global.ProxyTag }).Should().BeTrue();
        }
        else
        {
            var cfg = JsonUtils.Deserialize<SingboxConfig>(new CoreConfigSingboxService(context).GenerateClientConfigContent().Data!.ToString())!;
            var names = cfg.inbounds.Single(i => i.tag == AvailabilityProbeEndpoint.Tag).users.Select(a => a.username);
            await string.Join(' ', names).Should().BeEqualTo("probe route0");
            var rule = cfg.route.rules[0];
            await rule.auth_user!.Single().Should().BeEqualTo("route0");
            await cfg.outbounds.Any(o => o.tag == rule.outbound && o.server == "203.0.113.9").Should().BeTrue();
            await (cfg.route.rules[1] is { auth_user: null, outbound: Global.ProxyTag }).Should().BeTrue();
        }
    }

    /// <summary>
    /// Xray sends what a group without a working server is to carry through the first outbound of all, the selected server.
    /// For a watched pin that would look like a group that works, and the program would leave from another country.
    /// </summary>
    [Test]
    public async Task APinnedGroupThatIsDead_LooksDead()
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.Xray);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var (one, two) = (CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, "m1", "m1"), CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, "m2", "m2"));
        var group = CoreConfigTestFactory.CreatePolicyGroupNode(ECoreType.Xray, "g", "Germany", ["m1", "m2"]);
        var context = CoreConfigTestFactory.CreateContext(config, CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray), ECoreType.Xray) with
        {
            AvailabilityProbe = Probe with { Routes = new Dictionary<string, string> { ["v2pn-pin:g"] = "route0" } },
        };
        foreach (var node in new[] { one, two, group })
        {
            context.AllProxiesMap[node.IndexId] = node;
        }
        context.AllProxiesMap["remark:v2pn-pin:g"] = group;

        var cfg = JsonUtils.Deserialize<V2rayConfig>(new CoreConfigV2rayService(context).GenerateClientConfigContent().Data!.ToString())!;

        var balancer = cfg.routing.balancers!.Single();
        await cfg.routing.rules[0].balancerTag.Should().BeEqualTo(balancer.tag);
        await balancer.fallbackTag!.StartsWith(balancer.selector!.Single(), StringComparison.Ordinal).Should().BeTrue();
        await cfg.outbounds.Any(o => o.tag == balancer.fallbackTag).Should().BeTrue();
    }

    [Test]
    public async Task NoProbeLeavesTheConfigWithoutTheExtraInbound()
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.Xray);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var node = CoreConfigTestFactory.CreateVmessNode(ECoreType.Xray);
        var context = CoreConfigTestFactory.CreateContext(config, node, ECoreType.Xray);

        var result = new CoreConfigV2rayService(context).GenerateClientConfigContent();

        await result.Data!.ToString().Should().NotContain(AvailabilityProbeEndpoint.Tag);
    }
}

public class V2pnAvailabilityFallbackTests
{
    private const string Url = "https://www.google.com/generate_204";

    [Test]
    public async Task ADownCheckSiteDoesNotFailAWorkingServer()
    {
        var asked = new List<string>();
        var result = await ConnectionHandler.CheckWithFallbackAsync(url =>
        {
            asked.Add(url);
            return Task.FromResult(asked.Count == 1 ? new AvailabilityCheckResult(AvailabilityState.Unreachable)
                : new AvailabilityCheckResult(AvailabilityState.Available, 40));
        }, Url);

        await result.IsAvailable.Should().BeTrue();
        await result.CheckUrlFailed.Should().BeTrue();
        await new Uri(asked[1]).Host.Should().NotBeEqualTo("www.google.com");
    }

    [Test]
    [Arguments(AvailabilityState.Unreachable, AvailabilityState.Unreachable)]
    [Arguments(AvailabilityState.TimedOut, AvailabilityState.TimedOut)]
    [Arguments(AvailabilityState.TimedOut, AvailabilityState.Unreachable)]
    public async Task BothAddressesSilentMeansTheServerIsNotResponding(AvailabilityState first, AvailabilityState second)
    {
        var calls = 0;
        var result = await ConnectionHandler.CheckWithFallbackAsync(_ =>
            Task.FromResult(new AvailabilityCheckResult(++calls == 1 ? first : second)), Url);

        await result.State.Should().BeEqualTo(AvailabilityState.NoResponse);
        await result.PrimaryFailure.Should().BeEqualTo(first);
        await result.CanSearchForReplacement.Should().BeTrue();
    }

    [Test]
    [Arguments(AvailabilityState.TlsFailed, AvailabilityState.TimedOut)]
    [Arguments(AvailabilityState.TimedOut, AvailabilityState.TlsFailed)]
    [Arguments(AvailabilityState.TlsFailed, AvailabilityState.TlsFailed)]
    public async Task TlsFailureNeverTriggersReplacement(AvailabilityState first, AvailabilityState second)
    {
        var calls = 0;
        var result = await ConnectionHandler.CheckWithFallbackAsync(_ =>
            Task.FromResult(new AvailabilityCheckResult(++calls == 1 ? first : second)), Url);

        await result.State.Should().BeEqualTo(AvailabilityState.TlsFailed);
        await result.CanSearchForReplacement.Should().BeFalse();
    }

    [Test]
    public async Task AHealthySecureFallbackDoesNotEraseThePrimaryTlsIssue()
    {
        var asked = new List<string>();
        var result = await ConnectionHandler.CheckWithFallbackAsync(url =>
        {
            asked.Add(url);
            return Task.FromResult(asked.Count == 1 ? new AvailabilityCheckResult(AvailabilityState.TlsFailed)
                : new AvailabilityCheckResult(AvailabilityState.Available, 40));
        }, Url);
        await new Uri(asked[1]).Scheme.Should().BeEqualTo("https");
        await result.IsAvailable.Should().BeTrue();
        await result.CheckUrlFailed.Should().BeTrue();
        await result.PrimaryFailure.Should().BeEqualTo(AvailabilityState.TlsFailed);
        await result.CanSearchForReplacement.Should().BeFalse();
    }

    [Test]
    public async Task AnHttpErrorIsNotRetriedElsewhere()
    {
        var calls = 0;
        var result = await ConnectionHandler.CheckWithFallbackAsync(_ =>
        {
            calls++;
            return Task.FromResult(new AvailabilityCheckResult(AvailabilityState.UnexpectedStatus, HttpStatus: 500));
        }, Url);

        await calls.Should().BeEqualTo(1);
        await result.HttpStatus.Should().BeEqualTo(500);
    }
}
