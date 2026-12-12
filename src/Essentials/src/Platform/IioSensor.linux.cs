#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.Devices.Sensors;

namespace Microsoft.Maui.ApplicationModel
{
	// Polls a Linux Industrial I/O (IIO) sensor exposed under /sys/bus/iio/devices.
	sealed class IioSensor
	{
		const string IioBasePath = "/sys/bus/iio/devices";

		readonly Func<string, bool> tryLocateDevice;
		readonly Action processReadings;
		readonly object syncRoot = new();

		string? devicePath;
		bool searched;
		CancellationTokenSource? cancellation;
		Task? pollTask;

		internal IioSensor(Func<string, bool> tryLocateDevice, Action processReadings)
		{
			this.tryLocateDevice = tryLocateDevice;
			this.processReadings = processReadings;
		}

		internal bool IsSupported
		{
			get
			{
				lock (syncRoot)
					return EnsureDevicePath() is not null;
			}
		}

		internal void Start(SensorSpeed sensorSpeed)
		{
			lock (syncRoot)
			{
				if (EnsureDevicePath() is null)
					throw new FeatureNotSupportedException("No matching IIO sensor device was found on this system.");

				StopCore();

				cancellation = new CancellationTokenSource();
				var interval = SensorSpeedToInterval(sensorSpeed);
				var token = cancellation.Token;
				pollTask = Task.Run(() => PollLoopAsync(interval, token), token);
			}
		}

		internal void Stop()
		{
			lock (syncRoot)
				StopCore();
		}

		void StopCore()
		{
			if (cancellation is null)
				return;

			cancellation.Cancel();
			try
			{
				pollTask?.Wait(TimeSpan.FromSeconds(1));
			}
			catch (AggregateException ex) when (ex.InnerException is OperationCanceledException)
			{
			}

			cancellation.Dispose();
			cancellation = null;
			pollTask = null;
		}

		internal static double ReadDoubleOrDefault(string path, double fallback = double.NaN) =>
			TryReadValue(path) ?? fallback;

		internal static double? TryReadValue(string path)
		{
			try
			{
				Span<byte> buffer = stackalloc byte[128];
				using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);

				var bytesRead = stream.Read(buffer);
				if (bytesRead == 0)
					return null;

				var text = Encoding.ASCII.GetString(buffer[..bytesRead]).Trim();
				return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				return null;
			}
		}

		static TimeSpan SensorSpeedToInterval(SensorSpeed speed) => speed switch
		{
			SensorSpeed.Fastest => TimeSpan.FromMilliseconds(16),
			SensorSpeed.Game => TimeSpan.FromMilliseconds(20),
			SensorSpeed.UI => TimeSpan.FromMilliseconds(60),
			_ => TimeSpan.FromMilliseconds(200),
		};

		string? EnsureDevicePath()
		{
			if (devicePath is not null)
				return Directory.Exists(devicePath) ? devicePath : null;

			if (searched)
				return null;

			searched = true;

			try
			{
				if (!Directory.Exists(IioBasePath))
					return null;

				foreach (var directory in Directory.EnumerateDirectories(IioBasePath, "iio:device*"))
				{
					if (tryLocateDevice(directory))
					{
						devicePath = directory;
						return directory;
					}
				}
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
			}

			return null;
		}

		async Task PollLoopAsync(TimeSpan interval, CancellationToken token)
		{
			try
			{
				using var timer = new PeriodicTimer(interval);
				while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
				{
					try
					{
						processReadings();
					}
					catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
					{
					}
				}
			}
			catch (OperationCanceledException)
			{
			}
		}
	}
}
