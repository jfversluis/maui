using Microsoft.Maui.Hosting;
using Microsoft.Maui.LifecycleEvents;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

/// <summary>
/// Hosts a runtime test application and calls <see cref="OnStarted"/> once its first window is created.
/// </summary>
abstract class RuntimeTestApplication : MauiGtkApplication
{
	protected IApplication Application => ((IPlatformApplication)this).Application;

	protected abstract MauiAppBuilder CreateMauiAppBuilder();

	protected virtual void OnStarted()
	{
	}

	protected sealed override MauiApp CreateMauiApp()
	{
		var builder = CreateMauiAppBuilder();
		builder.ConfigureLifecycleEvents(events => events.AddLinux(linux => linux.OnLaunched(_ => OnStarted())));
		return builder.Build();
	}
}
