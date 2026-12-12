using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.LifecycleEvents
{
	public static partial class AppHostBuilderExtensions
	{
		internal static MauiAppBuilder ConfigureCrossPlatformLifecycleEvents(this MauiAppBuilder builder) =>
			builder.ConfigureLifecycleEvents(events => events.AddLinux(OnConfigureLifeCycle));

		internal static MauiAppBuilder ConfigureWindowEvents(this MauiAppBuilder builder) =>
			builder;

		static void OnConfigureLifeCycle(ILinuxLifecycleBuilder linux)
		{
			linux
				.OnWindowCreated(window =>
				{
					window.GetWindow()?.Created();
				})
				.OnWindowClosed(window =>
				{
					window.GetWindow()?.Destroying();
				});
		}
	}
}
