using Gtk;

namespace Microsoft.Maui.Platform
{
	internal static class FontExtensions
	{
		internal static string ToCss(this IFontManager fontManager, Font font) =>
			fontManager is FontManager linuxFontManager
				? linuxFontManager.GetFontCss(font)
				: FontManager.GetFallbackFontCss(font);

		internal static void UpdateFont(this Widget widget, ITextStyle textStyle, IFontManager fontManager) =>
			widget.UpdateCss(fontManager.ToCss(textStyle.Font), "Font");
	}
}
