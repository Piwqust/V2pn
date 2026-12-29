using ServiceLib.ViewModels;

namespace ServiceLib.Tests.ViewModels;

public class OptionSettingPortTests
{
    [Test]
    public async Task ExtraPortsMustFitWithoutRejectingAnInactiveLanPreference()
    {
        await OptionSettingViewModel.ValidLocalPort(-1, false, false, false).Should().BeFalse();
        await OptionSettingViewModel.ValidLocalPort(0, false, false, false).Should().BeFalse();
        await OptionSettingViewModel.ValidLocalPort(65536, false, false, false).Should().BeFalse();
        await OptionSettingViewModel.ValidLocalPort(65535, true, false, false).Should().BeFalse();
        await OptionSettingViewModel.ValidLocalPort(65534, true, false, true).Should().BeTrue();
        await OptionSettingViewModel.ValidLocalPort(65534, false, true, true).Should().BeFalse();
        await OptionSettingViewModel.ValidLocalPort(65533, true, true, true).Should().BeTrue();
        await OptionSettingViewModel.ValidLocalPort(10808, false, true, false).Should().BeTrue();
    }
}
