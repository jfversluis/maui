using System;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.LifecycleEvents;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui
{
	/// <summary>
	/// Defines the core behavior of a .NET MAUI application running on Linux with GTK 4.
	/// </summary>
	public abstract class MauiGtkApplication : IPlatformApplication
	{
		const string MauiApplicationIdMetadataKey = "MauiApplicationId";

		Gtk.Application? _platformApplication;
		IServiceProvider? _services;
		IApplication? _application;

		/// <summary>
		/// When overridden in a derived class, creates the <see cref="MauiApp"/> to be used in this application.
		/// </summary>
		/// <returns>The built <see cref="MauiApp"/>.</returns>
		protected abstract MauiApp CreateMauiApp();

		/// <summary>Gets the running GTK application, or <see langword="null"/> before <see cref="Run(string[])"/>.</summary>
		public static MauiGtkApplication? Current => IPlatformApplication.Current as MauiGtkApplication;

		/// <summary>Gets the GTK application that hosts this MAUI application.</summary>
		public Gtk.Application PlatformApplication =>
			_platformApplication ?? throw new InvalidOperationException("The GTK application has not been started.");

		/// <summary>
		/// Gets the GTK application identifier. Defaults to the <c>MauiApplicationId</c> assembly metadata
		/// that the build generates from <c>ApplicationId</c>.
		/// </summary>
		protected virtual string? ApplicationId => ResolveApplicationId();

		IServiceProvider IPlatformApplication.Services => _services!;

		IApplication IPlatformApplication.Application => _application!;

		/// <summary>Starts the GTK main loop and returns its exit code.</summary>
		/// <param name="args">The command-line arguments for the application.</param>
		public int Run(string[] args)
		{
			GtkRuntime.EnsureSupported();

			// The thread running the GLib main loop owns the UI, even if another thread asked for a dispatcher first.
			Dispatching.Dispatcher.SetMainThread(Environment.CurrentManagedThreadId);

			var applicationId = ApplicationId;
			if (applicationId is not null && !Gio.Application.IdIsValid(applicationId))
				applicationId = null;

			_platformApplication = Gtk.Application.New(applicationId, Gio.ApplicationFlags.DefaultFlags);
			_platformApplication.OnActivate += OnActivate;
			_platformApplication.OnShutdown += OnShutdown;

			return _platformApplication.RunWithSynchronizationContext(args);
		}

		void OnActivate(Gio.Application sender, EventArgs args)
		{
			var platformApplication = PlatformApplication;

			// Activating a running GTK application again only presents its existing windows.
			if (_application is not null)
			{
				platformApplication.GetActiveWindow()?.Present();
				return;
			}

			IPlatformApplication.Current = this;

			var mauiApp = CreateMauiApp();
			var rootContext = new MauiContext(mauiApp.Services);
			var applicationContext = rootContext.MakeApplicationScope(platformApplication);

			_services = applicationContext.Services;

			_services.InvokeLifecycleEvents<LinuxLifecycle.OnActivated>(del => del(platformApplication));

			_application = _services.GetRequiredService<IApplication>();

			platformApplication.SetApplicationHandler(_application, applicationContext);

			ThemeManager.StartMonitoring();

			platformApplication.CreatePlatformWindow(_application, null);

			_services.InvokeLifecycleEvents<LinuxLifecycle.OnLaunched>(del => del(platformApplication));
		}

		void OnShutdown(Gio.Application sender, EventArgs args)
		{
			if (_platformApplication is null)
				return;

			_services?.InvokeLifecycleEvents<LinuxLifecycle.OnShutdown>(del => del(_platformApplication));

			_platformApplication.OnActivate -= OnActivate;
			_platformApplication.OnShutdown -= OnShutdown;
		}

		string? ResolveApplicationId() =>
			GetApplicationId(GetType().Assembly) ??
			(Assembly.GetEntryAssembly() is Assembly entryAssembly ? GetApplicationId(entryAssembly) : null);

		static string? GetApplicationId(Assembly assembly)
		{
			foreach (var metadata in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
			{
				if (string.Equals(metadata.Key, MauiApplicationIdMetadataKey, StringComparison.Ordinal) &&
					!string.IsNullOrWhiteSpace(metadata.Value))
				{
					return metadata.Value;
				}
			}

			return null;
		}
	}
}
