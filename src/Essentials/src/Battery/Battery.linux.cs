#nullable enable
using System;
using System.IO;
using System.Threading;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices
{
	partial class BatteryImplementation : IBattery
	{
		const string PowerSupplyDirectory = "/sys/class/power_supply";
		static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

		Timer? batteryTimer;

		void StartBatteryListeners()
		{
			StopBatteryListeners();
			batteryTimer = new Timer(static state =>
			{
				var battery = (BatteryImplementation)state!;
				PlatformUtils.BeginInvokeOnMainThread(battery.OnBatteryInfoChanged);
			}, this, PollInterval, PollInterval);
		}

		void StopBatteryListeners()
		{
			batteryTimer?.Dispose();
			batteryTimer = null;
		}

		public double ChargeLevel
		{
			get
			{
				var battery = FindPowerSupply("Battery");
				if (battery is null)
					return 1.0;

				var capacity = ReadValue(battery, "capacity");
				return int.TryParse(capacity, out var percent) ? Math.Clamp(percent, 0, 100) / 100.0 : 1.0;
			}
		}

		public BatteryState State
		{
			get
			{
				var battery = FindPowerSupply("Battery");
				if (battery is null)
					return BatteryState.NotPresent;

				return ReadValue(battery, "status")?.ToLowerInvariant() switch
				{
					"charging" => BatteryState.Charging,
					"discharging" => BatteryState.Discharging,
					"full" => BatteryState.Full,
					"not charging" => BatteryState.NotCharging,
					_ => BatteryState.Unknown
				};
			}
		}

		public BatteryPowerSource PowerSource
		{
			get
			{
				if (IsSupplyOnline("Mains"))
					return BatteryPowerSource.AC;

				if (IsSupplyOnline("USB") || IsSupplyOnline("USB_C") || IsSupplyOnline("USB_PD"))
					return BatteryPowerSource.Usb;

				return State switch
				{
					BatteryState.Discharging => BatteryPowerSource.Battery,
					BatteryState.Charging or BatteryState.Full or BatteryState.NotCharging => BatteryPowerSource.AC,
					BatteryState.NotPresent => BatteryPowerSource.AC,
					_ => BatteryPowerSource.Unknown
				};
			}
		}

		void StartEnergySaverListeners()
		{
		}

		void StopEnergySaverListeners()
		{
		}

		public EnergySaverStatus EnergySaverStatus => EnergySaverStatus.Off;

		static bool IsSupplyOnline(string type)
		{
			try
			{
				if (!Directory.Exists(PowerSupplyDirectory))
					return false;

				foreach (var directory in Directory.EnumerateDirectories(PowerSupplyDirectory))
				{
					if (string.Equals(ReadValue(directory, "type"), type, StringComparison.OrdinalIgnoreCase) &&
						ReadValue(directory, "online") == "1")
						return true;
				}
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
			}

			return false;
		}

		static string? FindPowerSupply(string type)
		{
			try
			{
				if (!Directory.Exists(PowerSupplyDirectory))
					return null;

				foreach (var directory in Directory.EnumerateDirectories(PowerSupplyDirectory))
				{
					if (!string.Equals(ReadValue(directory, "type"), type, StringComparison.OrdinalIgnoreCase))
						continue;

					// Skip peripheral batteries (mice, keyboards) which report scope "Device".
					if (string.Equals(ReadValue(directory, "scope"), "Device", StringComparison.OrdinalIgnoreCase))
						continue;

					return directory;
				}
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
			}

			return null;
		}

		static string? ReadValue(string directory, string file)
		{
			try
			{
				var path = Path.Combine(directory, file);
				return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				return null;
			}
		}
	}
}
