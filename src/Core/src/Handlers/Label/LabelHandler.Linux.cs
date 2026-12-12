using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class LabelHandler : ViewHandler<ILabel, Gtk.Label>
	{
		protected override Gtk.Label CreatePlatformView()
		{
			var label = Gtk.Label.New(string.Empty);
			label.SetWrap(true);
			label.SetWrapMode(Pango.WrapMode.WordChar);
			label.SetXalign(0);
			return label;
		}

		public static void MapText(ILabelHandler handler, ILabel label) =>
			handler.PlatformView?.SetText(label.Text ?? string.Empty);

		public static void MapTextColor(ILabelHandler handler, ILabel label) =>
			handler.PlatformView?.UpdateTextColor(label);

		public static void MapCharacterSpacing(ILabelHandler handler, ILabel label) =>
			handler.PlatformView?.UpdateCharacterSpacing(label);

		public static void MapFont(ILabelHandler handler, ILabel label) =>
			handler.PlatformView?.UpdateFont(label, handler.GetRequiredService<IFontManager>());

		public static void MapHorizontalTextAlignment(ILabelHandler handler, ILabel label)
		{
			if (handler.PlatformView is not { } platformView)
				return;

			platformView.SetXalign(label.HorizontalTextAlignment.ToXAlign());
			platformView.SetJustify(label.HorizontalTextAlignment switch
			{
				TextAlignment.Center => Gtk.Justification.Center,
				TextAlignment.End => Gtk.Justification.Right,
				_ => Gtk.Justification.Left,
			});
		}

		public static void MapVerticalTextAlignment(ILabelHandler handler, ILabel label) =>
			handler.PlatformView?.SetYalign(label.VerticalTextAlignment.ToYAlign());

		public static void MapTextDecorations(ILabelHandler handler, ILabel label) =>
			handler.PlatformView?.UpdateCss(label.TextDecorations.ToCssTextDecoration());

		public static void MapIsTextSelectable(ILabelHandler handler, ILabel label) =>
			handler.PlatformView?.SetSelectable(label.IsTextSelectable);

		public static void MapMaxLines(ILabelHandler handler, ILabel label)
		{
			// MaxLines is mapped by Controls.Label on Linux.
		}

		public static void MapPadding(ILabelHandler handler, ILabel label) =>
			handler.PlatformView?.UpdatePadding(label.Padding);

		public static void MapLineHeight(ILabelHandler handler, ILabel label) =>
			handler.PlatformView?.UpdateCss(label.LineHeight > 0
				? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"line-height: {label.LineHeight};")
				: null);
	}
}
