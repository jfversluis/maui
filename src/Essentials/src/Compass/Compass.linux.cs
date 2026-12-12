#nullable enable
using System;
using System.IO;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class CompassImplementation : ICompass
	{
		// True-north channels are excluded: HeadingMagneticNorth is relative to magnetic north.
		static readonly string[] HeadingCandidates =
		{
			"in_rot_from_north_magnetic_tilt_comp_raw",
			"in_rot_from_north_magnetic_raw",
		};

		IioSensor? sensor;
		string? headingPath;
		double scale = 1.0;

		IioSensor Sensor => sensor ??= new IioSensor(TryLocateDevice, ProcessReadings);

		bool PlatformIsSupported => Sensor.IsSupported;

		void PlatformStart(SensorSpeed sensorSpeed, bool applyLowPassFilter) => Sensor.Start(sensorSpeed);

		void PlatformStop() => Sensor.Stop();

		bool TryLocateDevice(string directory)
		{
			foreach (var attribute in HeadingCandidates)
			{
				var path = Path.Combine(directory, attribute);
				if (!File.Exists(path))
					continue;

				headingPath = path;
				scale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, attribute.Replace("_raw", "_scale", StringComparison.Ordinal)), 1.0);
				return true;
			}

			return false;
		}

		void ProcessReadings()
		{
			if (headingPath is null)
				return;

			var heading = IioSensor.ReadDoubleOrDefault(headingPath);
			if (double.IsNaN(heading))
				return;

			RaiseReadingChanged(new CompassData(heading * scale));
		}
	}
}
