using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Networking
{
	partial class ConnectivityImplementation : IConnectivity
	{
		const string RouteTablePath = "/proc/net/route";
		const string Ipv6RouteTablePath = "/proc/net/ipv6_route";
		const string NetClassPath = "/sys/class/net";

		public NetworkAccess NetworkAccess
		{
			get
			{
				try
				{
					if (!File.Exists(RouteTablePath))
						return NetworkAccess.Unknown;

					if (HasIpv4DefaultRoute() || HasIpv6DefaultRoute())
						return NetworkAccess.Internet;

					return GetActiveInterfaces().Any() ? NetworkAccess.Local : NetworkAccess.None;
				}
				catch
				{
					return NetworkAccess.Unknown;
				}
			}
		}

		public IEnumerable<ConnectionProfile> ConnectionProfiles
		{
			get
			{
				var profiles = new List<ConnectionProfile>();
				try
				{
					foreach (var dir in GetActiveInterfaces())
					{
						// Wireless adapters expose a wireless or phy80211 directory
						if (Directory.Exists(Path.Combine(dir, "wireless")) || Directory.Exists(Path.Combine(dir, "phy80211")))
						{
							profiles.Add(ConnectionProfile.WiFi);
							continue;
						}

						var typePath = Path.Combine(dir, "type");
						var type = File.Exists(typePath) ? File.ReadAllText(typePath).Trim() : string.Empty;

						// ARPHRD_ETHER; virtual bridges/tunnels without a device link are not physical ethernet
						if (type == "1" && Directory.Exists(Path.Combine(dir, "device")))
							profiles.Add(ConnectionProfile.Ethernet);
						else if (Path.GetFileName(dir).StartsWith("wwan", StringComparison.Ordinal))
							profiles.Add(ConnectionProfile.Cellular);
						else if (Path.GetFileName(dir).StartsWith("bnep", StringComparison.Ordinal))
							profiles.Add(ConnectionProfile.Bluetooth);
						else
							profiles.Add(ConnectionProfile.Unknown);
					}
				}
				catch
				{
				}

				return profiles.Distinct().ToList();
			}
		}

		void StartListeners()
		{
			NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
			NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
		}

		void StopListeners()
		{
			NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
			NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
		}

		void OnNetworkAddressChanged(object sender, EventArgs e) =>
			OnConnectivityChanged();

		void OnNetworkAvailabilityChanged(object sender, NetworkAvailabilityEventArgs e) =>
			OnConnectivityChanged();

		static IEnumerable<string> GetActiveInterfaces()
		{
			if (!Directory.Exists(NetClassPath))
				yield break;

			foreach (var dir in Directory.EnumerateDirectories(NetClassPath))
			{
				if (Path.GetFileName(dir) == "lo")
					continue;

				var operstatePath = Path.Combine(dir, "operstate");
				if (!File.Exists(operstatePath))
					continue;

				var state = File.ReadAllText(operstatePath).Trim();

				// Some virtual interfaces (e.g. tun, wireguard) always report "unknown" while up
				if (state is "up" or "unknown")
					yield return dir;
			}
		}

		static bool HasIpv4DefaultRoute()
		{
			foreach (var line in File.ReadLines(RouteTablePath).Skip(1))
			{
				var parts = line.Split('\t', StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length >= 2 && parts[1] == "00000000")
					return true;
			}

			return false;
		}

		static bool HasIpv6DefaultRoute()
		{
			if (!File.Exists(Ipv6RouteTablePath))
				return false;

			foreach (var line in File.ReadLines(Ipv6RouteTablePath))
			{
				var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length >= 10 && parts[0] == "00000000000000000000000000000000" && parts[1] == "00" && parts[9] != "lo")
					return true;
			}

			return false;
		}
	}
}
