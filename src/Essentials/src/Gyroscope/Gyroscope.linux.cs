#nullable enable
using System.IO;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class GyroscopeImplementation : IGyroscope
	{
		IioSensor? sensor;
		string? xPath, yPath, zPath;
		double scale = 1.0;

		IioSensor Sensor => sensor ??= new IioSensor(TryLocateDevice, ProcessReadings);

		bool PlatformIsSupported => Sensor.IsSupported;

		void PlatformStart(SensorSpeed sensorSpeed) => Sensor.Start(sensorSpeed);

		void PlatformStop() => Sensor.Stop();

		bool TryLocateDevice(string directory)
		{
			var x = Path.Combine(directory, "in_anglvel_x_raw");
			var y = Path.Combine(directory, "in_anglvel_y_raw");
			var z = Path.Combine(directory, "in_anglvel_z_raw");
			if (!File.Exists(x) || !File.Exists(y) || !File.Exists(z))
				return false;

			xPath = x;
			yPath = y;
			zPath = z;
			scale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_anglvel_scale"), 1.0);
			return true;
		}

		void ProcessReadings()
		{
			if (xPath is null || yPath is null || zPath is null)
				return;

			var x = IioSensor.ReadDoubleOrDefault(xPath);
			var y = IioSensor.ReadDoubleOrDefault(yPath);
			var z = IioSensor.ReadDoubleOrDefault(zPath);
			if (double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(z))
				return;

			// IIO reports rad/s after scaling, matching MAUI.
			RaiseReadingChanged(new GyroscopeData(x * scale, y * scale, z * scale));
		}
	}
}
