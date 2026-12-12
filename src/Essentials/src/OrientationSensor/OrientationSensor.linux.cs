#nullable enable
using System;
using System.Globalization;
using System.IO;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class OrientationSensorImplementation : IOrientationSensor
	{
		IioSensor? sensor;
		string? quaternionPath;
		double scale = 1.0;

		IioSensor Sensor => sensor ??= new IioSensor(TryLocateDevice, ProcessReadings);

		bool PlatformIsSupported => Sensor.IsSupported;

		void PlatformStart(SensorSpeed sensorSpeed) => Sensor.Start(sensorSpeed);

		void PlatformStop() => Sensor.Stop();

		bool TryLocateDevice(string directory)
		{
			var path = Path.Combine(directory, "in_rot_quaternion_raw");
			if (!File.Exists(path))
				return false;

			quaternionPath = path;
			scale = IioSensor.ReadDoubleOrDefault(Path.Combine(directory, "in_rot_scale"), 1.0);
			return true;
		}

		void ProcessReadings()
		{
			if (quaternionPath is null)
				return;

			var text = File.ReadAllText(quaternionPath).Trim();
			if (text.Length == 0)
				return;

			// IIO quaternion drivers report "x y z w", matching OrientationSensorData's argument order.
			var parts = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length < 4 ||
				!TryParse(parts[0], out var x) ||
				!TryParse(parts[1], out var y) ||
				!TryParse(parts[2], out var z) ||
				!TryParse(parts[3], out var w))
				return;

			RaiseReadingChanged(new OrientationSensorData(x * scale, y * scale, z * scale, w * scale));
		}

		static bool TryParse(string value, out double result) =>
			double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
	}
}
