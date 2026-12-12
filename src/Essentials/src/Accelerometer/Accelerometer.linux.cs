#nullable enable
using System.IO;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class AccelerometerImplementation
	{
		const double StandardGravity = 9.80665;

		IioSensor? sensor;
		string? xPath, yPath, zPath;
		double xScale = 1.0, yScale = 1.0, zScale = 1.0;
		double xOffset, yOffset, zOffset;

		IioSensor Sensor => sensor ??= new IioSensor(TryLocateDevice, ProcessReadings);

		public bool IsSupported => Sensor.IsSupported;

		void PlatformStart(SensorSpeed sensorSpeed) => Sensor.Start(sensorSpeed);

		void PlatformStop() => Sensor.Stop();

		bool TryLocateDevice(string directory)
		{
			var x = Path.Combine(directory, "in_accel_x_raw");
			var y = Path.Combine(directory, "in_accel_y_raw");
			var z = Path.Combine(directory, "in_accel_z_raw");
			if (!File.Exists(x) || !File.Exists(y) || !File.Exists(z))
				return false;

			xPath = x;
			yPath = y;
			zPath = z;

			var commonScale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_accel_scale"), 1.0);
			xScale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_accel_x_scale"), commonScale);
			yScale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_accel_y_scale"), commonScale);
			zScale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_accel_z_scale"), commonScale);

			xOffset = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_accel_x_offset"), 0.0);
			yOffset = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_accel_y_offset"), 0.0);
			zOffset = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_accel_z_offset"), 0.0);

			return true;
		}

		void ProcessReadings()
		{
			if (xPath is null || yPath is null || zPath is null)
				return;

			var rawX = IioSensor.ReadDoubleOrDefault(xPath);
			var rawY = IioSensor.ReadDoubleOrDefault(yPath);
			var rawZ = IioSensor.ReadDoubleOrDefault(zPath);
			if (double.IsNaN(rawX) || double.IsNaN(rawY) || double.IsNaN(rawZ))
				return;

			// IIO reports m/s² after scaling; MAUI reports acceleration in G.
			OnChanged(new AccelerometerData(
				(rawX + xOffset) * xScale / StandardGravity,
				(rawY + yOffset) * yScale / StandardGravity,
				(rawZ + zOffset) * zScale / StandardGravity));
		}
	}
}
