using Microsoft.Maui.Devices;

namespace Microsoft.Maui.Essentials.LinuxRuntimeTests;

public class PlatformIdentityTests
{
	[Fact]
	public void DeviceInfo_ReportsGtkDesktopIdentity()
	{
		Assert.Equal(DevicePlatform.Create("GTK"), DeviceInfo.Current.Platform);
		Assert.Equal(DeviceIdiom.Desktop, DeviceInfo.Current.Idiom);
	}
}
