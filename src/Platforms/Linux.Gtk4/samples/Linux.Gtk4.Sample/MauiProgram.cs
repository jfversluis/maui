#if FONTAWESOME_SAMPLE
using MauiIcons.FontAwesome;
using MauiIcons.FontAwesome.Solid;
#endif
using Microsoft.Maui.Platforms.Linux.Gtk4.Hosting;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Hosting;
using Microsoft.Maui.Platforms.Linux.Gtk4.BlazorWebView;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.LifecycleEvents;

namespace Microsoft.Maui.Platforms.Linux.Gtk4.Sample;

public static class MauiProgram
{

	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp
			.CreateBuilder()
			.UseMauiAppLinuxGtk4<App>()
			.AddLinuxGtk4Essentials()
#if FONTAWESOME_SAMPLE
			.UseFontAwesomeMauiIcons()
			.UseFontAwesomeSolidMauiIcons()
#endif
			;

		builder.ConfigureFonts(fonts =>
		{
			fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
		});

		builder.Services.AddLinuxGtk4BlazorWebView();


		return builder.Build();
	}
}
