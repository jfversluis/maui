using System;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Maui.Platform
{
	internal static partial class MauiContextExtensions
	{
		public static Gtk.Window GetPlatformWindow(this IMauiContext mauiContext) =>
			mauiContext.Services.GetRequiredService<Gtk.Window>();

		public static Gtk.Window? GetOptionalPlatformWindow(this IMauiContext mauiContext) =>
			mauiContext.Services.GetService<Gtk.Window>();

		public static IServiceProvider GetApplicationServices(this IMauiContext mauiContext) =>
			IPlatformApplication.Current?.Services
				?? throw new InvalidOperationException("Unable to find Application Services");
	}
}
