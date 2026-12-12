using System;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ApplicationHandler : ElementHandler<IApplication, Gtk.Application>
	{
		public static partial void MapTerminate(ApplicationHandler handler, IApplication application, object? args)
		{
			handler.PlatformView.Quit();
		}

		public static partial void MapOpenWindow(ApplicationHandler handler, IApplication application, object? args)
		{
			handler.PlatformView?.CreatePlatformWindow(application, args as OpenWindowRequest);
		}

		public static partial void MapCloseWindow(ApplicationHandler handler, IApplication application, object? args)
		{
			if (args is IWindow window && window.Handler?.PlatformView is Gtk.Window gtkWindow)
				gtkWindow.Close();
		}

		public static partial void MapActivateWindow(ApplicationHandler handler, IApplication application, object? args)
		{
			if (args is IWindow window && window.Handler?.PlatformView is Gtk.Window gtkWindow)
				gtkWindow.Present();
		}

		internal static partial void MapAppTheme(ApplicationHandler handler, IApplication application)
		{
			ThemeManager.SetTheme(application.UserAppTheme);
			application.ThemeChanged();
		}
	}
}
