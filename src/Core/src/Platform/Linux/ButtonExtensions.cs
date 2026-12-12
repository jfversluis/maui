using System.Runtime.CompilerServices;

namespace Microsoft.Maui.Platform;

internal static class ButtonExtensions
{
	sealed class ButtonContent
	{
		public string? Text;
		public Gdk.Texture? Image;
	}

	static readonly ConditionalWeakTable<Gtk.Button, ButtonContent> s_content = new();

	internal static void UpdateText(this Gtk.Button button, IText text) =>
		button.UpdateText(text.Text);

	internal static void UpdateText(this Gtk.Button button, string? text)
	{
		s_content.GetOrCreateValue(button).Text = text;
		button.UpdateContent();
	}

	internal static void UpdateImage(this Gtk.Button button, Gdk.Texture? image)
	{
		s_content.GetOrCreateValue(button).Image = image;
		button.UpdateContent();
	}

	internal static void UpdateStrokeColor(this Gtk.Widget button, IButtonStroke buttonStroke) =>
		button.UpdateCss(buttonStroke.StrokeColor is { } color ? $"border-color: {color.ToCssColor()};" : null);

	internal static void UpdateStrokeThickness(this Gtk.Widget button, IButtonStroke buttonStroke) =>
		button.UpdateCss(buttonStroke.StrokeThickness >= 0
			? $"border-width: {WidgetCssExtensions.CssPx(buttonStroke.StrokeThickness)}; border-style: solid;"
			: null);

	internal static void UpdateCornerRadius(this Gtk.Widget button, IButtonStroke buttonStroke) =>
		button.UpdateCss(buttonStroke.CornerRadius >= 0
			? $"border-radius: {WidgetCssExtensions.CssPx(buttonStroke.CornerRadius)};"
			: null);

	static void UpdateContent(this Gtk.Button button)
	{
		var content = s_content.GetOrCreateValue(button);
		if (content.Image is null)
		{
			button.SetLabel(content.Text ?? string.Empty);
			return;
		}

		var box = Gtk.Box.New(Gtk.Orientation.Horizontal, 6);
		box.SetHalign(Gtk.Align.Center);
		box.Append(Gtk.Image.NewFromPaintable(content.Image));
		if (!string.IsNullOrEmpty(content.Text))
			box.Append(Gtk.Label.New(content.Text));
		button.SetChild(box);
	}
}
