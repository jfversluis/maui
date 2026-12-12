using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

public sealed class AccessibilityContractTests
{
	[Theory]
	[InlineData(4, 14, false)]
	[InlineData(4, 16, true)]
	[InlineData(5, 0, true)]
	public void HelpTextVersionGate_MatchesGtkIntroductionVersion(
		uint major,
		uint minor,
		bool expected)
	{
		Assert.Equal(expected, GtkRuntime.IsVersionAtLeast(major, minor, 4, 16));
	}
}
