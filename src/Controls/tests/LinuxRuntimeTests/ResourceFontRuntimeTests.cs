using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public sealed class ResourceFontRuntimeTests
{
	[GtkRuntimeFact]
	public void MauiFontOutput_RegistersWithFontManager()
	{
		using var app = MauiApp.CreateBuilder()
			.UseMauiApp<Application>()
			.ConfigureFonts(fonts => fonts.AddFont("OpenSans-Regular.ttf", "AcceptanceOpenSans"))
			.Build();

		var manager = Assert.IsType<FontManager>(app.Services.GetRequiredService<IFontManager>());
		var css = manager.GetFontCss(Font.OfSize("AcceptanceOpenSans", 14));

		Assert.Contains("font-family:", css, StringComparison.Ordinal);
		Assert.Contains("Open Sans", css, StringComparison.OrdinalIgnoreCase);
	}

	[GtkRuntimeTheory]
	[InlineData("OpenSans-Regular.ttf#Open Sans")]
	[InlineData("fonts/OpenSans-Regular.ttf#")]
	[InlineData("Assets/Fonts/OpenSans-Regular.ttf#opensans")]
	public void FontFilePathWithFamilySuffix_ResolvesRegisteredFont(string family)
	{
		using var app = MauiApp.CreateBuilder()
			.UseMauiApp<Application>()
			.ConfigureFonts(fonts => fonts.AddFont("OpenSans-Regular.ttf", "AcceptanceOpenSans"))
			.Build();

		var manager = Assert.IsType<FontManager>(app.Services.GetRequiredService<IFontManager>());
		var css = manager.GetFontCss(Font.OfSize(family, 14));

		Assert.Contains("font-family: \"Open Sans\";", css, StringComparison.Ordinal);
	}
}
