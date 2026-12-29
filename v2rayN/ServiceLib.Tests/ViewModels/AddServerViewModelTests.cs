using ReactiveUI.Builder;
using ServiceLib.Tests.CoreConfig;
using ServiceLib.ViewModels;

namespace ServiceLib.Tests.ViewModels;

[NotInParallel]
public class AddServerViewModelTests
{
    static AddServerViewModelTests()
    {
        RxAppBuilder.CreateReactiveUIBuilder().WithCoreServices().BuildApp();
    }

    [Test]
    public async Task ProviderSelectionUpdatesSharedTlsAndRealityFieldsWithoutTouchingOriginalProfile()
    {
        var original = new ProfileItem { IndexId = "existing", ConfigType = EConfigType.VLESS, Network = nameof(ETransport.xdrive) };
        var vm = new AddServerViewModel(original);
        var changed = new HashSet<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        vm.XdriveProvider = "Google Drive";
        await vm.Address.Should().BeEqualTo("www.google.com");
        await vm.Port.Should().BeEqualTo(443);
        await vm.Sni.Should().BeEqualTo("www.google.com");
        await vm.Alpn.Should().BeEqualTo("h2");
        await vm.StreamSecurity.Should().BeEqualTo(Global.StreamSecurity);
        vm.Sni = "edited.invalid";
        vm.Fingerprint = "chrome";
        vm.StreamSecurity = Global.StreamSecurityReality;
        await vm.SelectedSource.Sni.Should().BeEqualTo("edited.invalid");
        await vm.SelectedSource.Fingerprint.Should().BeEqualTo("chrome");
        foreach (var field in new[] { "Address", "Port", "Sni", "Fingerprint", "Alpn", "StreamSecurity" })
            await changed.Contains(field).Should().BeTrue();
        await original.Address.Should().BeEqualTo(string.Empty);
        await original.Port.Should().BeEqualTo(0);
    }

    [Test]
    public async Task OpeningAnExistingXdriveServerDoesNotReapplyDefaults()
    {
        var original = new ProfileItem
        {
            IndexId = "existing", ConfigType = EConfigType.VLESS, Network = nameof(ETransport.xdrive),
            StreamSecurity = Global.StreamSecurityReality, Alpn = "", Sni = ""
        };
        original.SetTransportExtra(new TransportExtraItem { XdriveService = "google-drive" });
        var vm = new AddServerViewModel(original);
        await vm.XdriveProvider.Should().BeEqualTo("Google Drive");
        await vm.StreamSecurity.Should().BeEqualTo(Global.StreamSecurityReality);
        await vm.Sni.Should().BeEqualTo("");
        await vm.Alpn.Should().BeEqualTo("");
        original.SetTransportExtra(new TransportExtraItem { XdriveService = "local" });
        await new AddServerViewModel(original).XdriveService.Should().BeEqualTo("local");
    }

    [Test]
    public async Task ChoosingAReplacementFileIsOnlyADraftAndFailedImportCanBeRetried()
    {
        var original = new ProfileItem
        {
            IndexId = "profile", ConfigType = EConfigType.Custom, Remarks = "old", Address = "old.json",
            PreSocksPort = 10808, DisplayLog = true
        };
        var vm = new AddServer2ViewModel(original) { Remarks = "draft", DisplayLog = false, PreSocksPortText = "10810" };
        vm.BrowseServer("sample/replacement.json");
        await vm.Address.Should().BeEqualTo("replacement.json");
        await vm.SelectedSource.Address.Should().BeEqualTo("old.json");
        await vm.IsModified.Should().BeFalse();
        await original.Remarks.Should().BeEqualTo("old");
        await original.Address.Should().BeEqualTo("old.json");
        var first = await vm.TrySaveAsync((item, _) =>
        {
            item.Address = "rewritten.json";
            item.IndexId = "unexpected";
            return Task.FromResult(-1);
        });
        await first.Should().BeFalse();
        await vm.IsModified.Should().BeFalse();
        var retry = await vm.TrySaveAsync(async (item, import) =>
        {
            await import.Should().BeTrue();
            await item.IndexId.Should().BeEqualTo("profile");
            await item.Address.Should().BeEqualTo("sample/replacement.json");
            await item.Remarks.Should().BeEqualTo("draft");
            await item.DisplayLog.Should().BeFalse();
            await item.PreSocksPort.Should().BeEqualTo(10810);
            return 0;
        });
        await retry.Should().BeTrue();
        await vm.IsModified.Should().BeTrue();
    }

    [Test]
    public async Task XdriveServices_ShouldContainExpectedServices()
    {
        await Global.XdriveServices.Count.Should().BeEqualTo(3);
        await Global.XdriveServices[0].Should().BeEqualTo("google-drive");
        await Global.XdriveServices[1].Should().BeEqualTo("s3");
        await Global.XdriveServices[2].Should().BeEqualTo("local");
    }

    [Test]
    public async Task AddServerViewModel_ShouldBindXdrivePropertiesFromTransportExtra()
    {
        CoreConfigTestFactory.BindAppManagerConfig(CoreConfigTestFactory.CreateConfig());

        var profile = new ProfileItem
        {
            IndexId = "test-node",
            ConfigType = EConfigType.VLESS,
            Address = "example.com",
            Port = 443,
            Network = nameof(ETransport.xdrive),
        };
        profile.SetTransportExtra(new TransportExtraItem
        {
            XdriveService = "s3",
            XdriveRemoteFolder = "/remote/path",
            XdriveSecrets = "sec1,sec2",
            XdriveS3Endpoint = "s3.example.com",
            XdriveS3Region = "us-west-2",
            XdriveS3Bucket = "my-bucket",
            XdriveS3PathStyle = true,
            XdriveExtra = "{\"concurrency\":4}",
        });

        var vm = new AddServerViewModel(profile);

        await vm.XdriveService.Should().BeEqualTo("s3");
        await vm.XdriveRemoteFolder.Should().BeEqualTo("/remote/path");
        await vm.XdriveSecrets.Should().BeEqualTo("sec1,sec2");
        await vm.XdriveS3Endpoint.Should().BeEqualTo("s3.example.com");
        await vm.XdriveS3Region.Should().BeEqualTo("us-west-2");
        await vm.XdriveS3Bucket.Should().BeEqualTo("my-bucket");
        await vm.XdriveS3PathStyle.Should().BeEqualTo(true);
        await vm.XdriveExtra.Should().BeEqualTo("{\"concurrency\":4}");
    }

    [Test]
    public async Task AddServerViewModel_TransportFriendlyProperties_ShouldAdaptToXdrive()
    {
        CoreConfigTestFactory.BindAppManagerConfig(CoreConfigTestFactory.CreateConfig());

        var profile = new ProfileItem
        {
            IndexId = "test-node",
            ConfigType = EConfigType.VLESS,
            Address = "example.com",
            Port = 443,
            Network = nameof(ETransport.xdrive),
        };
        profile.SetTransportExtra(new TransportExtraItem
        {
            XdriveService = "s3",
            XdriveRemoteFolder = "/folder",
            XdriveS3Endpoint = "s3.custom.endpoint",
            XdriveExtra = "{\"segmentBytes\":1024}",
        });

        var vm = new AddServerViewModel(profile);

        // Getters
        await vm.TransportHeaderType.Should().BeEqualTo("s3");
        await vm.TransportHost.Should().BeEqualTo("s3.custom.endpoint");
        await vm.TransportPath.Should().BeEqualTo("/folder");
        await vm.TransportExtraText.Should().BeEqualTo("{\"segmentBytes\":1024}");

        // Setters
        vm.TransportHeaderType = "google-drive";
        await vm.XdriveService.Should().BeEqualTo("google-drive");
        await vm.TransportHeaderType.Should().BeEqualTo("google-drive");

        vm.TransportHost = "s3.new.endpoint";
        await vm.XdriveS3Endpoint.Should().BeEqualTo("s3.new.endpoint");
        await vm.TransportHost.Should().BeEqualTo("s3.new.endpoint");

        vm.TransportPath = "/new/folder";
        await vm.XdriveRemoteFolder.Should().BeEqualTo("/new/folder");
        await vm.TransportPath.Should().BeEqualTo("/new/folder");

        vm.TransportExtraText = "{\"flushIntervalMs\":500}";
        await vm.XdriveExtra.Should().BeEqualTo("{\"flushIntervalMs\":500}");
        await vm.TransportExtraText.Should().BeEqualTo("{\"flushIntervalMs\":500}");
    }

    [Test]
    public async Task AddServerViewModel_SaveServerAsync_ShouldPersistXdriveFields()
    {
        CoreConfigTestFactory.BindAppManagerConfig(CoreConfigTestFactory.CreateConfig());

        var profile = new ProfileItem
        {
            IndexId = "test-node",
            Remarks = "test remarks",
            ConfigType = EConfigType.VLESS,
            Address = "example.com",
            Port = 443,
            Password = Guid.NewGuid().ToString(),
            Network = nameof(ETransport.xdrive),
        };

        var vm = new AddServerViewModel(profile);
        vm.XdriveService = "s3";
        vm.XdriveRemoteFolder = "/backup";
        vm.XdriveSecrets = "key,secret";
        vm.XdriveS3Endpoint = "s3.amazonaws.com";
        vm.XdriveS3Region = "eu-central-1";
        vm.XdriveS3Bucket = "bucket-1";
        vm.XdriveS3PathStyle = false;
        vm.XdriveExtra = "{\"concurrency\":8}";

        var saveMethod = typeof(AddServerViewModel).GetMethod("SaveServerAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)saveMethod.Invoke(vm, null)!;

        var extra = vm.SelectedSource.GetTransportExtra();
        await extra.XdriveService.Should().BeEqualTo("s3");
        await extra.XdriveRemoteFolder.Should().BeEqualTo("/backup");
        await extra.XdriveSecrets.Should().BeEqualTo("key,secret");
        await extra.XdriveS3Endpoint.Should().BeEqualTo("s3.amazonaws.com");
        await extra.XdriveS3Region.Should().BeEqualTo("eu-central-1");
        await extra.XdriveS3Bucket.Should().BeEqualTo("bucket-1");
        await extra.XdriveS3PathStyle.Should().BeEqualTo(false);
        await extra.XdriveExtra.Should().BeEqualTo("{\"concurrency\":8}");
    }

    [Test]
    public async Task Localization_ShouldProvideXdriveStrings()
    {
        await ResUI.XdriveService.IsNotEmpty().Should().BeTrue();
        await ResUI.XdriveRemoteFolder.IsNotEmpty().Should().BeTrue();
        await ResUI.XdriveSecrets.IsNotEmpty().Should().BeTrue();
        await ResUI.XdriveS3Endpoint.IsNotEmpty().Should().BeTrue();
        await ResUI.XdriveS3Region.IsNotEmpty().Should().BeTrue();
        await ResUI.XdriveS3Bucket.IsNotEmpty().Should().BeTrue();
        await ResUI.XdriveS3PathStyle.IsNotEmpty().Should().BeTrue();
        await ResUI.XdriveExtra.IsNotEmpty().Should().BeTrue();
    }
}
