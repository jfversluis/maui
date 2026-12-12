namespace Microsoft.Maui.Platform
{
	internal static class GtkWindowExtensions
	{
		internal static IWindow? GetWindow(this Gtk.Window platformWindow)
		{
			foreach (var window in WindowExtensions.GetWindows())
			{
				if (window?.Handler?.PlatformView is Gtk.Window gtkWindow && gtkWindow == platformWindow)
					return window;
			}

			return null;
		}

		internal static WindowRootViewContainer? GetRootContainer(this Gtk.Window platformWindow) =>
			platformWindow.GetChild() switch
			{
				WindowRootViewContainer root => root,
				Gtk.Overlay overlay => overlay.GetChild() as WindowRootViewContainer,
				_ => null,
			};
	}
}
