#nullable enable
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	// Uses GeoClue's "where-am-i" utility, which talks to the GeoClue2 D-Bus service.
	partial class GeolocationImplementation : IGeolocation
	{
		static readonly string[] WhereAmICandidates =
		{
			"/usr/bin/where-am-i",
			"/usr/local/bin/where-am-i",
			"/usr/libexec/geoclue-2.0/demos/where-am-i",
			"/usr/lib/geoclue-2.0/demos/where-am-i",
		};

		readonly object listeningLock = new();
		CancellationTokenSource? listeningCancellation;
		Location? lastKnownLocation;

		public bool IsListeningForeground
		{
			get
			{
				lock (listeningLock)
					return listeningCancellation is not null;
			}
		}

		public bool IsEnabled => ResolveWhereAmIPath() is not null;

		public Task<Location?> GetLastKnownLocationAsync() =>
			Task.FromResult(lastKnownLocation);

		public async Task<Location?> GetLocationAsync(GeolocationRequest request, CancellationToken cancellationToken)
		{
			ArgumentNullException.ThrowIfNull(request);

			var location = await QueryLocationAsync(request.Timeout, cancellationToken).ConfigureAwait(false);
			lastKnownLocation = location;
			return location;
		}

		public Task<bool> StartListeningForegroundAsync(GeolocationListeningRequest request)
		{
			ValidateListeningRequest(request);

			if (!IsEnabled)
				throw new FeatureNotEnabledException("Linux geolocation requires GeoClue's 'where-am-i' utility.");

			CancellationTokenSource cancellation;
			lock (listeningLock)
			{
				if (listeningCancellation is not null)
					throw new InvalidOperationException("Already listening to location updates.");

				listeningCancellation = cancellation = new CancellationTokenSource();
			}

			_ = ListenAsync(request, cancellation);
			return Task.FromResult(true);
		}

		public void StopListeningForeground()
		{
			CancellationTokenSource? cancellation;
			lock (listeningLock)
			{
				cancellation = listeningCancellation;
				listeningCancellation = null;
			}

			cancellation?.Cancel();
		}

		async Task ListenAsync(GeolocationListeningRequest request, CancellationTokenSource cancellation)
		{
			var token = cancellation.Token;
			var delay = request.MinimumTime > TimeSpan.Zero ? request.MinimumTime : TimeSpan.FromSeconds(1);
			Location? lastReported = null;

			try
			{
				while (!token.IsCancellationRequested)
				{
					var location = await QueryLocationAsync(Timeout.InfiniteTimeSpan, token).ConfigureAwait(false);
					lastKnownLocation = location;

					var shouldReport = lastReported is null ||
						request.MinimumDistance <= 0 ||
						Location.CalculateDistance(lastReported, location, DistanceUnits.Kilometers) * 1000 >= request.MinimumDistance;

					if (shouldReport && !token.IsCancellationRequested)
					{
						lastReported = location;
						MainThread.BeginInvokeOnMainThread(() =>
						{
							if (!token.IsCancellationRequested)
								OnLocationChanged(location);
						});
					}

					await Task.Delay(delay, token).ConfigureAwait(false);
				}
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
			}
			catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or IOException or System.ComponentModel.Win32Exception)
			{
				var shouldReport = false;
				lock (listeningLock)
				{
					if (ReferenceEquals(listeningCancellation, cancellation))
					{
						listeningCancellation = null;
						shouldReport = true;
					}
				}

				if (shouldReport)
					MainThread.BeginInvokeOnMainThread(() => OnLocationError(GeolocationError.PositionUnavailable));
			}
			finally
			{
				lock (listeningLock)
				{
					if (ReferenceEquals(listeningCancellation, cancellation))
						listeningCancellation = null;
				}

				cancellation.Dispose();
			}
		}

		static async Task<Location> QueryLocationAsync(TimeSpan timeout, CancellationToken cancellationToken)
		{
			var commandPath = ResolveWhereAmIPath()
				?? throw new FeatureNotEnabledException("Linux geolocation requires GeoClue's 'where-am-i' utility.");

			using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			if (timeout > TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
				timeoutSource.CancelAfter(timeout);

			var token = timeoutSource.Token;
			var startInfo = new ProcessStartInfo(commandPath)
			{
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
			};
			startInfo.Environment["LC_ALL"] = "C";
			startInfo.Environment["LANG"] = "C";

			using var process = Process.Start(startInfo)
				?? throw new InvalidOperationException("GeoClue's 'where-am-i' utility could not be started.");
			using var registration = token.Register(() => KillProcess(process));

			var errorTask = process.StandardError.ReadToEndAsync(token);
			var output = new StringBuilder();

			try
			{
				while (await process.StandardOutput.ReadLineAsync(token).ConfigureAwait(false) is { } line)
				{
					output.AppendLine(line);

					// where-am-i keeps running and prints updates; stop after the first complete fix.
					if (line.TrimStart().StartsWith("Accuracy:", StringComparison.OrdinalIgnoreCase) &&
						TryParseOutput(output.ToString()) is { } fix)
					{
						KillProcess(process);
						return fix;
					}
				}

				await process.WaitForExitAsync(token).ConfigureAwait(false);
				var error = await errorTask.ConfigureAwait(false);

				return TryParseOutput(output.ToString())
					?? throw new InvalidOperationException($"GeoClue failed with exit code {process.ExitCode}: {error.Trim()}");
			}
			catch
			{
				KillProcess(process);
				throw;
			}
		}

		internal static Location? TryParseOutput(string output)
		{
			double? latitude = null;
			double? longitude = null;
			double? accuracy = null;
			double? altitude = null;

			foreach (var line in output.Split('\n'))
			{
				var trimmed = line.Trim();
				if (trimmed.StartsWith("Latitude:", StringComparison.OrdinalIgnoreCase))
					latitude = ParseValue(trimmed);
				else if (trimmed.StartsWith("Longitude:", StringComparison.OrdinalIgnoreCase))
					longitude = ParseValue(trimmed);
				else if (trimmed.StartsWith("Accuracy:", StringComparison.OrdinalIgnoreCase))
					accuracy = ParseValue(trimmed);
				else if (trimmed.StartsWith("Altitude:", StringComparison.OrdinalIgnoreCase))
					altitude = ParseValue(trimmed);
			}

			if (latitude is null || longitude is null)
				return null;

			return new Location(latitude.Value, longitude.Value)
			{
				Accuracy = accuracy,
				Altitude = altitude,
				Timestamp = DateTimeOffset.UtcNow,
			};
		}

		static double? ParseValue(string line)
		{
			var separator = line.IndexOf(':', StringComparison.Ordinal);
			if (separator < 0)
				return null;

			var value = line[(separator + 1)..].Trim();
			var space = value.IndexOf(' ', StringComparison.Ordinal);
			if (space >= 0)
				value = value[..space];

			value = value.TrimEnd('\u00b0');

			return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
		}

		static string? ResolveWhereAmIPath()
		{
			foreach (var candidate in WhereAmICandidates)
			{
				if (File.Exists(candidate))
					return candidate;
			}

			return null;
		}

		static void KillProcess(Process process)
		{
			try
			{
				if (!process.HasExited)
					process.Kill(entireProcessTree: true);
			}
			catch (InvalidOperationException)
			{
			}
		}
	}
}
