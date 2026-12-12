#nullable enable
using System.IO;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class BarometerImplementation : IBarometer
	{
		IioSensor? sensor;
		string? pressurePath;
		double scale = 1.0;

		IioSensor Sensor => sensor ??= new IioSensor(TryLocateDevice, ProcessReadings);

		public bool IsSupported => Sensor.IsSupported;

		void PlatformStart(SensorSpeed sensorSpeed) => Sensor.Start(sensorSpeed);

		void PlatformStop() => Sensor.Stop();

		bool TryLocateDevice(string directory)
		{
			var path = Path.Combine(directory, "in_pressure_raw");
			if (!File.Exists(path))
				return false;

			pressurePath = path;
			scale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_pressure_scale"), 1.0);
			return true;
		}

		void ProcessReadings()
		{
			if (pressurePath is null)
				return;

			var raw = IioSensor.ReadDoubleOrDefault(pressurePath);
			if (double.IsNaN(raw))
				return;

			// IIO reports kPa after scaling; MAUI reports hPa.
			RaiseReadingChanged(new BarometerData(raw * scale * 10.0));
		}
	}
}
