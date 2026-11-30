using ServiceLib.Services;

namespace ServiceLib.Tests.V2pn;

/// <summary>Why a core would not start, read from what it wrote, with nothing secret left in what is shown.</summary>
// The last tests share V2pnCoreWatch's state.
[NotInParallel(V2pnCoreWatchTests.SharedState)]
public class V2pnCoreErrorTests
{
    private static V2pnCoreError? Read(params string[] output) => V2pnCoreError.Read(output);

    // As Xray 26 wrote it for a server with a broken REALITY key (tried in a sandbox), the folder made up.
    private const string XrayRealityKey =
        "Failed to start: main: failed to load config files: [C:\\Users\\Ivan Petrov\\AppData\\Local\\V2pn\\binConfigs\\config.json] "
        + "> infra/conf: failed to build outbound config with tag proxy > infra/conf: failed to build stream settings for outbound detour "
        + "> infra/conf: Failed to build REALITY config. > infra/conf: invalid \"password\": SbVKOEMjK0sIlbwg4akyBg5mL5KZwwB-ed4eEE7YnRc";

    [Test]
    public async Task XraysBrokenRealityKey_IsNamed_AndTheKeyIsNotShown()
    {
        var error = Read("Xray 26.10.1 (Xray, Penetrates Everything.)", "A unified platform for anti-censorship.", XrayRealityKey)!;

        await error.Kind.Should().BeEqualTo(EV2pnCoreErrorKind.ServerKey);
        await error.IsAboutTheServer.Should().BeTrue();
        await error.Code.Should().BeEqualTo("server-key");
        await error.Line.Should().BeEqualTo("invalid \"password\": …");
    }

    [Test]
    public async Task SingBoxAndMihomo_AreReadToo_ColoursAndAll()
    {
        var singBox = Read("\u001b[31mFATAL\u001b[0m[0000] decode config at config.json: outbounds[0].tls.reality.public_key: invalid public_key")!;
        await singBox.Kind.Should().BeEqualTo(EV2pnCoreErrorKind.ServerKey);
        await singBox.Line.Should().Contain("outbounds[0].tls.reality.public_key");

        var mihomo = Read("time=\"2026-11-27T12:00:00Z\" level=info msg=\"Start initial configuration\"",
            "time=\"2026-11-27T12:00:00Z\" level=fatal msg=\"Parse config error: proxy 0: unsupport proxy type: warp\"")!;
        await mihomo.Kind.Should().BeEqualTo(EV2pnCoreErrorKind.ServerSettings);
        await mihomo.Line.Should().Contain("unsupport proxy type: warp");
    }

    [Test]
    public async Task TheUsualCauses_AreToldApart()
    {
        await Read("Failed to start: app/router: failed to load geosite: TWITCH-ADS > infra/conf: code not found in geosite.dat: TWITCH-ADS")!
            .Kind.Should().BeEqualTo(EV2pnCoreErrorKind.RuleList);
        await Read("Failed to start: transport/internet/tcp: listen tcp 127.0.0.1:10809: bind: Only one usage of each socket address is normally permitted.")!
            .Kind.Should().BeEqualTo(EV2pnCoreErrorKind.PortInUse);
        await Read("FATAL[0000] start service: initialize inbound/tun[tun-in]: configure tun interface: Access is denied.")!
            .Kind.Should().BeEqualTo(EV2pnCoreErrorKind.NoPermission);
        await Read("Failed to start: main: failed to load config files > infra/conf: failed to build outbound config with tag proxy > infra/conf: unknown transport protocol: quicx")!
            .Kind.Should().BeEqualTo(EV2pnCoreErrorKind.ServerSettings);
        var other = Read("Failed to start: app/dns: something nobody has seen yet")!;
        await other.Kind.Should().BeEqualTo(EV2pnCoreErrorKind.Other);
        await (other.Code == null).Should().BeTrue();
    }

    [Test]
    public async Task AnOutputThatNamesNoReason_IsNotGuessedAt()
    {
        await (Read("Xray 26.10.1 started", "[Warning] core: Xray 26.10.1 started") == null).Should().BeTrue();
        await (Read() == null).Should().BeTrue();
    }

    [Test]
    public async Task NothingSecretIsLeftInAShownLine()
    {
        var secrets = new[]
        {
            "de-fra-1.provider-example.com", "203.0.113.77", "2001:db8:85a3::8a2e:370:7334",
            "8f14e45f-ceea-467f-a0f6-4a8b6d9b1c2e", "SbVKOEMjK0sIlbwg4akyBg5mL5KZwwB", "hunter2-password", "Ivan Petrov",
            "vless://someone@host", "0123abcd",
        };
        var line = "dial de-fra-1.provider-example.com:443 at 203.0.113.77:8443 and [2001:db8:85a3::8a2e:370:7334]:443, "
            + "uuid=8f14e45f-ceea-467f-a0f6-4a8b6d9b1c2e, key SbVKOEMjK0sIlbwg4akyBg5mL5KZwwB4, password: hunter2-password, "
            + "shortId: 0123abcd, link vless://someone@host.example:443?pbk=x, open C:\\Users\\Ivan Petrov\\V2pn\\bin\\geosite.dat: not found";

        var shown = V2pnCoreError.Redact(line);

        foreach (var secret in secrets)
        {
            await shown.Should().NotContain(secret);
        }
        // What helps stays.
        await shown.Should().Contain("geosite.dat: not found");
    }

    [Test]
    public async Task OrdinaryWordsAndFileNames_AreKept()
    {
        var line = "code not found in geosite.dat: category-ads-all, see config.json";

        await V2pnCoreError.Redact(line).Should().BeEqualTo(line);
    }

    [Test]
    public async Task TheControlChannel_GetsFixedWordsOnly()
    {
        await V2pnCoreError.Describe("server-key", V2pnControlText.English).Should().BeEqualTo("the server's REALITY key is not valid");
        await V2pnCoreError.Describe("server-key", V2pnControlText.Russian).Should().BeEqualTo("у сервера неправильный ключ REALITY");
        await (V2pnCoreError.Describe(null, V2pnControlText.English) == null).Should().BeTrue();
    }

    [Test]
    public async Task TheCoresOwnReason_OutranksTheGeneralFailureAroundIt()
    {
        var error = Read(XrayRealityKey)!;

        // As a core that exits within the first moments is reported: the general words first, then what it said.
        V2pnCoreWatch.NoteProblem("Failed to run the core, see the message");
        V2pnCoreWatch.NoteCoreError(error);
        V2pnCoreWatch.MarkFailed(EV2pnFailure.StartFailed);

        await (V2pnCoreWatch.CoreError == error).Should().BeTrue();
        await V2pnCoreWatch.FailureDetail.Should().BeEqualTo(error.Line);
        V2pnCoreWatch.MarkStarting();
        await (V2pnCoreWatch.CoreError == null).Should().BeTrue();
        V2pnCoreWatch.MarkStopped();
    }

    [Test]
    public async Task AProcessThatExitsAtOnce_StillHasItsLastWords()
    {
        var windows = OperatingSystem.IsWindows();
        using var process = new ProcessService(
            fileName: windows ? "cmd.exe" : "/bin/sh",
            arguments: windows ? "/c \"echo Failed to start: app: gone at once & exit /b 23\"" : "-c \"echo 'Failed to start: app: gone at once'; exit 23\"",
            workingDirectory: Path.GetTempPath(),
            displayLog: true,
            redirectInput: false,
            environmentVars: null,
            updateFunc: null);
        await process.StartAsync();
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (!process.HasExited && waited.Elapsed < TimeSpan.FromSeconds(20))
        {
            await Task.Delay(20);
        }

        await process.DrainOutputAsync(TimeSpan.FromSeconds(5));

        await V2pnCoreError.Read(process.OutputTail)!.Line.Should().Contain("gone at once");
    }

    [Test]
    public async Task AFailureKeepsTheCoresReason_UntilTheNextAttempt()
    {
        var error = Read(XrayRealityKey)!;

        V2pnCoreWatch.MarkFailed(EV2pnFailure.StartFailed, error: error);
        await (V2pnCoreWatch.CoreError == error).Should().BeTrue();
        await V2pnCoreWatch.FailureDetail.Should().BeEqualTo(error.Line);

        V2pnCoreWatch.ClearFailure();
        await (V2pnCoreWatch.CoreError == null).Should().BeTrue();
    }
}
