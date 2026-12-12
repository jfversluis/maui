namespace Microsoft.Maui.LifecycleEvents
{
	/// <summary>Lifecycle event delegates raised by the Linux (GTK 4) platform.</summary>
	public static class LinuxLifecycle
	{
		/// <summary>Raised when the GTK application is activated, before the MAUI application is created.</summary>
		public delegate void OnActivated(Gtk.Application application);

		/// <summary>Raised after the MAUI application and its first window are created.</summary>
		public delegate void OnLaunched(Gtk.Application application);

		/// <summary>Raised when the GTK application is shutting down.</summary>
		public delegate void OnShutdown(Gtk.Application application);

		/// <summary>Raised after a GTK window is created for a MAUI window.</summary>
		public delegate void OnWindowCreated(Gtk.Window window);

		/// <summary>Raised when a GTK window is closed.</summary>
		public delegate void OnWindowClosed(Gtk.Window window);

		internal delegate void OnMauiContextCreated(IMauiContext mauiContext);
	}
}
