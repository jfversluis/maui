using System.Globalization;
using System.Reflection;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

public class FontManagerTests
{
	[Theory]
	[InlineData("en-US", 32, "32")]
	[InlineData("fr-FR", 24.5, "24.5")]
	public void GetFontCss_ManagerAndFallback_UseInvariantPixelSizes(string culture, double size, string expected)
	{
		var previousCulture = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
			var font = Font.OfSize("Open Sans", size);
			var manager = new FontManager(new EmptyFontRegistrar());

			foreach (var css in new[] { manager.GetFontCss(font), FontManager.GetFallbackFontCss(font) })
			{
				Assert.Contains($"font-size: {expected}px;", css, StringComparison.Ordinal);
				Assert.Contains("font-family: \"Open Sans\";", css, StringComparison.Ordinal);
				Assert.DoesNotContain("pt;", css, StringComparison.Ordinal);
			}
		}
		finally
		{
			CultureInfo.CurrentCulture = previousCulture;
		}
	}

	[Fact]
	public void GetFontCss_DefaultFont_ReturnsEmptyFragmentForReset()
	{
		var manager = new FontManager(new EmptyFontRegistrar());

		Assert.Empty(manager.GetFontCss(Font.Default));
		Assert.Empty(FontManager.GetFallbackFontCss(Font.Default));
	}

	sealed class EmptyFontRegistrar : IFontRegistrar
	{
		public void Register(string filename, string? alias, Assembly assembly)
		{
		}

		public void Register(string filename, string? alias)
		{
		}

		public string? GetFont(string font) => null;
	}
}
