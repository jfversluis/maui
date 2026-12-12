using Microsoft.Maui.Handlers;
using Microsoft.Maui.LifecycleEvents;

namespace Microsoft.Maui.Platform
{
	/// <summary>Creates platform windows for a GTK application.</summary>
	public static class ApplicationExtensions
	{
		const int DefaultWindowWidth = 1024;
		const int DefaultWindowHeight = 768;

		/// <summary>Creates, connects and presents a GTK window for the next MAUI window.</summary>
		public static void CreatePlatformWindow(this Gtk.Application platformApplication, IApplication application, OpenWindowRequest? args)
		{
			if (application.Handler?.MauiContext is not IMauiContext applicationContext)
				return;

			var gtkWindow = Gtk.ApplicationWindow.New(platformApplication);
			gtkWindow.SetDefaultSize(DefaultWindowWidth, DefaultWindowHeight);

			var mauiContext = applicationContext.MakeWindowScope(gtkWindow, out _);
			applicationContext.Services.InvokeLifecycleEvents<LinuxLifecycle.OnMauiContextCreated>(del => del(mauiContext));

			var activationState = args?.State is not null
				? new ActivationState(mauiContext, args.State)
				: new ActivationState(mauiContext);

			var window = application.CreateWindow(activationState);

			gtkWindow.SetWindowHandler(window, mauiContext);
			DesktopIntegration.ApplyAppIcon(gtkWindow);

			applicationContext.Services.InvokeLifecycleEvents<LinuxLifecycle.OnWindowCreated>(del => del(gtkWindow));

			gtkWindow.Present();
		}
	}
}
