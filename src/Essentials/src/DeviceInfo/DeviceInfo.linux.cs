#nullable enable
using System;
using System.Collections.Generic;
using System.IO;

namespace Microsoft.Maui.Devices
{
	class DeviceInfoImplementation : IDeviceInfo
	{
		const string DmiDirectory = "/sys/devices/virtual/dmi/id";

		static readonly string[] VirtualMachineMarkers =
		{
			"VirtualBox", "VMware", "KVM", "QEMU", "Bochs", "Xen", "Parallels", "Virtual Machine", "innotek", "Microsoft Corporation Virtual",
		};

		readonly Lazy<(string Model, string Manufacturer)> hardwareInfo = new(ReadHardwareInfo);
		readonly Lazy<(string VersionString, Version Version)> osVersion = new(ReadOsVersion);

		public string Model => hardwareInfo.Value.Model;

		public string Manufacturer => hardwareInfo.Value.Manufacturer;

		public string Name => Environment.MachineName;

		public string VersionString => osVersion.Value.VersionString;

		public Version Version => osVersion.Value.Version;

		// "GTK" matches the platform name used by OnPlatform/Device.GTK in Controls.
		internal static readonly DevicePlatform GtkPlatform = DevicePlatform.Create("GTK");

		public DevicePlatform Platform => GtkPlatform;

		public DeviceIdiom Idiom => DeviceIdiom.Desktop;

		public DeviceType DeviceType
		{
			get
			{
				var model = Model;
				var manufacturer = Manufacturer;
				foreach (var marker in VirtualMachineMarkers)
				{
					if (model.Contains(marker, StringComparison.OrdinalIgnoreCase) ||
						manufacturer.Contains(marker, StringComparison.OrdinalIgnoreCase))
						return DeviceType.Virtual;
				}

				return DeviceType.Physical;
			}
		}

		static (string Model, string Manufacturer) ReadHardwareInfo()
		{
			var model = ReadFileOrDefault(Path.Combine(DmiDirectory, "product_name"), "Linux Device");
			var manufacturer = ReadFileOrDefault(Path.Combine(DmiDirectory, "sys_vendor"), "Unknown");
			return (model, manufacturer);
		}

		static (string VersionString, Version Version) ReadOsVersion()
		{
			var kernelVersion = Environment.OSVersion.Version;
			var values = ReadOsRelease();

			values.TryGetValue("VERSION_ID", out var versionId);
			if (!string.IsNullOrEmpty(versionId) && Version.TryParse(versionId.Contains('.', StringComparison.Ordinal) ? versionId : versionId + ".0", out var parsed))
				return (versionId, parsed);

			return (kernelVersion.ToString(), kernelVersion);
		}

		static Dictionary<string, string> ReadOsRelease()
		{
			var values = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (var path in new[] { "/etc/os-release", "/usr/lib/os-release" })
			{
				try
				{
					if (!File.Exists(path))
						continue;

					foreach (var line in File.ReadLines(path))
					{
						var separator = line.IndexOf('=', StringComparison.Ordinal);
						if (separator <= 0)
							continue;

						var key = line.Substring(0, separator).Trim();
						var value = line.Substring(separator + 1).Trim().Trim('"', '\'');
						values[key] = value;
					}

					break;
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
				}
			}

			return values;
		}

		static string ReadFileOrDefault(string path, string defaultValue)
		{
			try
			{
				var value = File.ReadAllText(path).Trim();
				return string.IsNullOrEmpty(value) ? defaultValue : value;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				return defaultValue;
			}
		}
	}
}
