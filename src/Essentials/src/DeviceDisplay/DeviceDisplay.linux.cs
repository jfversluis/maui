#nullable enable
using System;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices
{
	partial class DeviceDisplayImplementation
	{
		bool keepScreenOn;
		uint inhibitCookie;
		Gio.ListModel? monitors;

		protected override bool GetKeepScreenOn() => keepScreenOn;

		protected override void SetKeepScreenOn(bool keepScreenOn)
		{
			this.keepScreenOn = keepScreenOn;

			if (PlatformUtils.IsMainThread)
				ApplyKeepScreenOn();
			else
				PlatformUtils.BeginInvokeOnMainThread(ApplyKeepScreenOn);
		}

		void ApplyKeepScreenOn()
		{
			var application = PlatformUtils.GetApplication();

			if (keepScreenOn)
			{
				if (inhibitCookie != 0 || application is null)
					return;

				inhibitCookie = application.Inhibit(PlatformUtils.GetActiveWindow(), Gtk.ApplicationInhibitFlags.Idle, "Keep screen on");
			}
			else if (inhibitCookie != 0)
			{
				application?.Uninhibit(inhibitCookie);
				inhibitCookie = 0;
			}
		}

		protected override DisplayInfo GetMainDisplayInfo()
		{
			var display = Gdk.Display.GetDefault();
			if (display is null)
				return default;

			var monitor = GetMainMonitor(display);
			if (monitor is null)
				return default;

			monitor.GetGeometry(out var geometry);
			var scale = monitor.GetScaleFactor();
			var width = geometry.Width * scale;
			var height = geometry.Height * scale;
			var orientation = width >= height ? DisplayOrientation.Landscape : DisplayOrientation.Portrait;
			var refreshRate = monitor.GetRefreshRate() / 1000.0f;

			return new DisplayInfo(width, height, scale, orientation, DisplayRotation.Rotation0, refreshRate);
		}

		static Gdk.Monitor? GetMainMonitor(Gdk.Display display)
		{
			var window = PlatformUtils.GetActiveWindow();
			var surface = window?.GetSurface();
			if (surface is not null)
			{
				var current = display.GetMonitorAtSurface(surface);
				if (current is not null)
					return current;
			}

			var list = display.GetMonitors();
			return list.GetNItems() > 0 ? list.GetObject(0) as Gdk.Monitor : null;
		}

		protected override void StartScreenMetricsListeners()
		{
			var display = Gdk.Display.GetDefault();
			if (display is null)
				return;

			monitors = display.GetMonitors();
			monitors.OnItemsChanged += OnMonitorsChanged;
		}

		protected override void StopScreenMetricsListeners()
		{
			if (monitors is not null)
			{
				monitors.OnItemsChanged -= OnMonitorsChanged;
				monitors = null;
			}
		}

		void OnMonitorsChanged(Gio.ListModel sender, Gio.ListModel.ItemsChangedSignalArgs args) =>
			OnMainDisplayInfoChanged();
	}
}
