using Microsoft.Maui.Controls.Xaml;
using Microsoft.Maui.Devices;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

public sealed class GtkPlatformIdentityTests
{
	[Fact]
	public void GtkIdentity_MatchesPublicOnPlatformAndOnIdiomContracts()
	{
		Assert.Equal(DevicePlatform.Create("GTK"), DeviceInfo.Platform);
		Assert.Equal(DeviceIdiom.Desktop, DeviceInfo.Idiom);
		Assert.True(typeof(OnPlatformExtension).GetProperty(nameof(OnPlatformExtension.GTK))?.GetMethod?.IsPublic);
		Assert.True(typeof(OnIdiomExtension).GetProperty(nameof(OnIdiomExtension.Desktop))?.GetMethod?.IsPublic);
	}
}
