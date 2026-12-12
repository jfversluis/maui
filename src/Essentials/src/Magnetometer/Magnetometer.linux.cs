#nullable enable
using System.IO;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class MagnetometerImplementation
	{
		// IIO reports Gauss after scaling; MAUI reports microteslas (1 G = 100 µT).
		const double GaussToMicrotesla = 100.0;

		IioSensor? sensor;
		string? xPath, yPath, zPath;
		double xScale = 1.0, yScale = 1.0, zScale = 1.0;

		IioSensor Sensor => sensor ??= new IioSensor(TryLocateDevice, ProcessReadings);

		bool PlatformIsSupported => Sensor.IsSupported;

		void PlatformStart(SensorSpeed sensorSpeed) => Sensor.Start(sensorSpeed);

		void PlatformStop() => Sensor.Stop();

		bool TryLocateDevice(string directory)
		{
			var x = Path.Combine(directory, "in_magn_x_raw");
			var y = Path.Combine(directory, "in_magn_y_raw");
			var z = Path.Combine(directory, "in_magn_z_raw");
			if (!File.Exists(x) || !File.Exists(y) || !File.Exists(z))
				return false;

			xPath = x;
			yPath = y;
			zPath = z;

			var commonScale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_magn_scale"), 1.0);
			xScale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_magn_x_scale"), commonScale);
			yScale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_magn_y_scale"), commonScale);
			zScale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_magn_z_scale"), commonScale);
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

			RaiseReadingChanged(new MagnetometerData(
				x * xScale * GaussToMicrotesla,
				y * yScale * GaussToMicrotesla,
				z * zScale * GaussToMicrotesla));
		}
	}
}
