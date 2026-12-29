using ServiceLib.Services.CoreConfig;
using YamlDotNet.RepresentationModel;

namespace ServiceLib.Tests.V2pn;

public class MihomoLanTests
{
    [Test]
    public async Task PrivateMainPortAndAuthenticatedSeparateListenerSurviveSerialization()
    {
        var config = YamlUtils.FromYaml("""
            mixed-port: 10808
            allow-lan: true
            bind-address: '*'
            listeners:
              - {name: personal, type: http, port: 3128}
            """);
        var inbound = new InItem { LocalPort = 10808, UdpEnabled = true, User = "001", Pass = "true: # test" };
        CoreConfigClashService.AddLanListener(config, inbound);
        var yaml = YamlUtils.FromYaml(YamlUtils.ToYaml(config));
        await yaml["allow-lan"].ToString().Should().BeEqualTo("false");
        await yaml["bind-address"].ToString().Should().BeEqualTo("127.0.0.1");
        await yaml["mixed-port"].ToString().Should().BeEqualTo("10808");
        var listeners = (YamlSequenceNode)yaml["listeners"];
        await listeners.Children.Count.Should().BeEqualTo(2);
        await listeners[0]["name"].ToString().Should().BeEqualTo("personal");
        var lan = listeners[1];
        await lan["type"].ToString().Should().BeEqualTo("mixed");
        await lan["port"].ToString().Should().BeEqualTo("10810");
        await lan["users"][0]["username"].ToString().Should().BeEqualTo(inbound.User);
        await lan["users"][0]["password"].ToString().Should().BeEqualTo(inbound.Pass);
    }

    [Test]
    public async Task IncompleteCredentialsOrConflictingListenerCannotBecomeAnOpenPort()
    {
        foreach (var (config, user, pass) in new[]
        {
            ("mixed-port: 10808", "user", ""),
            ("mixed-port: 10808", "", "password"),
            ("listeners: [{ name: v2pn-lan }]", "user", "password")
        })
        {
            var rejected = false;
            try
            {
                CoreConfigClashService.AddLanListener(YamlUtils.FromYaml(config),
                    new InItem { LocalPort = 10808, User = user, Pass = pass });
            }
            catch (InvalidDataException)
            {
                rejected = true;
            }
            await rejected.Should().BeTrue();
        }
    }
}
