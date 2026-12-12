using Microsoft.Maui.Devices.Sensors;

namespace Microsoft.Maui.Essentials.LinuxRuntimeTests;

public sealed class GeolocationTests
{
	[Fact]
	public void GeoClueOutput_ParsesDegreeSuffixAndInvariantCoordinates()
	{
		var location = GeolocationImplementation.TryParseOutput(
			"""

			New location:
			Latitude:    47.620500°
			Longitude:   -122.349300°
			Accuracy:    12 meters
			Altitude:    18.500000 meters
			""");

		Assert.NotNull(location);
		Assert.Equal(47.6205, location.Latitude);
		Assert.Equal(-122.3493, location.Longitude);
		Assert.Equal(12, location.Accuracy);
		Assert.Equal(18.5, location.Altitude);
	}

	[Fact]
	public void GeoClueOutput_WithoutCompleteFix_ReturnsNull()
	{
		Assert.Null(GeolocationImplementation.TryParseOutput("Latitude:    47.620500°"));
	}
}
