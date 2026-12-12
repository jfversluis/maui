namespace Microsoft.Maui.LifecycleEvents
{
	/// <summary>Registers handlers for Linux (GTK 4) lifecycle events.</summary>
	public static class LinuxLifecycleBuilderExtensions
	{
		public static ILinuxLifecycleBuilder OnActivated(this ILinuxLifecycleBuilder lifecycle, LinuxLifecycle.OnActivated del) => lifecycle.OnEvent(del);
		public static ILinuxLifecycleBuilder OnLaunched(this ILinuxLifecycleBuilder lifecycle, LinuxLifecycle.OnLaunched del) => lifecycle.OnEvent(del);
		public static ILinuxLifecycleBuilder OnShutdown(this ILinuxLifecycleBuilder lifecycle, LinuxLifecycle.OnShutdown del) => lifecycle.OnEvent(del);
		public static ILinuxLifecycleBuilder OnWindowCreated(this ILinuxLifecycleBuilder lifecycle, LinuxLifecycle.OnWindowCreated del) => lifecycle.OnEvent(del);
		public static ILinuxLifecycleBuilder OnWindowClosed(this ILinuxLifecycleBuilder lifecycle, LinuxLifecycle.OnWindowClosed del) => lifecycle.OnEvent(del);

		internal static ILinuxLifecycleBuilder OnMauiContextCreated(this ILinuxLifecycleBuilder lifecycle, LinuxLifecycle.OnMauiContextCreated del) => lifecycle.OnEvent(del);
	}
}
