using System;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Maui.Devices.Sensors;

namespace Microsoft.Maui.ApplicationModel
{
	class MapImplementation : IMap
	{
		public Task OpenAsync(double latitude, double longitude, MapLaunchOptions options)
		{
			PlatformUtils.LaunchXdgOpen(GetMapsUri(latitude, longitude, options));
			return Task.CompletedTask;
		}

		public Task OpenAsync(Placemark placemark, MapLaunchOptions options)
		{
			PlatformUtils.LaunchXdgOpen(GetMapsUri(placemark, options));
			return Task.CompletedTask;
		}

		public Task<bool> TryOpenAsync(double latitude, double longitude, MapLaunchOptions options) =>
			Task.FromResult(PlatformUtils.TryStartXdgOpen(GetMapsUri(latitude, longitude, options)));

		public Task<bool> TryOpenAsync(Placemark placemark, MapLaunchOptions options) =>
			Task.FromResult(PlatformUtils.TryStartXdgOpen(GetMapsUri(placemark, options)));

		static string GetMapsUri(double latitude, double longitude, MapLaunchOptions options)
		{
			if (options == null)
				throw new ArgumentNullException(nameof(options));

			var lat = latitude.ToString(CultureInfo.InvariantCulture);
			var lng = longitude.ToString(CultureInfo.InvariantCulture);

			if (options.NavigationMode != NavigationMode.None)
				return $"https://www.openstreetmap.org/directions?{GetEngine(options.NavigationMode)}to={lat}%2C{lng}";

			// Desktop map applications such as GNOME Maps register for the geo: scheme (RFC 5870)
			if (PlatformUtils.HasMimeHandler("x-scheme-handler/geo"))
			{
				var label = string.IsNullOrEmpty(options.Name) ? string.Empty : $"?q={lat},{lng}({Uri.EscapeDataString(options.Name)})";
				return $"geo:{lat},{lng}{label}";
			}

			return $"https://www.openstreetmap.org/?mlat={lat}&mlon={lng}#map=15/{lat}/{lng}";
		}

		static string GetMapsUri(Placemark placemark, MapLaunchOptions options)
		{
			if (placemark == null)
				throw new ArgumentNullException(nameof(placemark));

			if (options == null)
				throw new ArgumentNullException(nameof(options));

			if (options.NavigationMode != NavigationMode.None)
				return $"https://www.openstreetmap.org/directions?{GetEngine(options.NavigationMode)}to={placemark.GetEscapedAddress()}";

			return $"https://www.openstreetmap.org/search?query={placemark.GetEscapedAddress()}";
		}

		static string GetEngine(NavigationMode mode) => mode switch
		{
			NavigationMode.Bicycling => "engine=fossgis_osrm_bike&",
			NavigationMode.Walking => "engine=fossgis_osrm_foot&",
			NavigationMode.Driving => "engine=fossgis_osrm_car&",
			_ => string.Empty,
		};
	}
}
