namespace Microsoft.Maui.Platform;

internal static class TextStyleExtensions
{
	internal static void UpdateTextColor(this Gtk.Widget widget, ITextStyle textStyle) =>
		widget.UpdateCss(textStyle.TextColor is { } color ? $"color: {color.ToCssColor()};" : null);

	internal static void UpdateCharacterSpacing(this Gtk.Widget widget, ITextStyle textStyle) =>
		widget.UpdateCss(textStyle.CharacterSpacing != 0
			? $"letter-spacing: {WidgetCssExtensions.CssPx(textStyle.CharacterSpacing)};"
			: null);

	internal static void UpdatePadding(this Gtk.Widget widget, Thickness padding) =>
		widget.UpdateCss(padding.IsNaN
			? null
			: $"padding: {WidgetCssExtensions.CssPx(padding.Top)} {WidgetCssExtensions.CssPx(padding.Right)} {WidgetCssExtensions.CssPx(padding.Bottom)} {WidgetCssExtensions.CssPx(padding.Left)};");
}
