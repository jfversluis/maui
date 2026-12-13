#nullable enable
using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.Handlers.Compatibility
{
	/// <summary>
	/// Linux renderer for the obsolete <see cref="Frame"/>: a content panel styled with CSS for the
	/// border color, corner radius, background and shadow.
	/// </summary>
	[Obsolete("Frame is obsolete as of .NET 9. Please use Border instead.")]
	public class FrameRenderer : ContentViewHandler
	{
		public static new IPropertyMapper<Frame, FrameRenderer> Mapper = new PropertyMapper<Frame, FrameRenderer>(ContentViewHandler.Mapper)
		{
			[Frame.BorderColorProperty.PropertyName] = MapFrameAppearance,
			[Frame.CornerRadiusProperty.PropertyName] = MapFrameAppearance,
			[Frame.HasShadowProperty.PropertyName] = MapFrameAppearance,
			[nameof(IView.Background)] = MapFrameAppearance,
			[VisualElement.BackgroundColorProperty.PropertyName] = MapFrameAppearance,
		};

		public FrameRenderer() : base(Mapper)
		{
		}

		public FrameRenderer(IPropertyMapper? mapper) : base(mapper ?? Mapper)
		{
		}

		protected override LayoutPanel CreatePlatformView()
		{
			var panel = base.CreatePlatformView();
			panel.SetOverflow(Gtk.Overflow.Hidden);
			return panel;
		}

		public static void MapFrameAppearance(FrameRenderer handler, Frame frame)
		{
			if (handler.PlatformView is not Gtk.Widget widget)
				return;

			var radius = frame.CornerRadius < 0 ? 5 : frame.CornerRadius;
			var css = $"border-radius: {WidgetCssExtensions.CssPx(radius)};";

			if (frame.BorderColor is { } borderColor)
				css += $" border: 1px solid {borderColor.ToCssColor()};";

			var backgroundCss = ((Paint?)frame.Background).ToCssBackground();
			if (backgroundCss is null && frame.BackgroundColor is { } backgroundColor)
				backgroundCss = new SolidPaint(backgroundColor).ToCssBackground();
			if (backgroundCss is not null)
				css += $" {backgroundCss}";

			if (frame.HasShadow)
				css += " box-shadow: 0 1px 4px rgba(0,0,0,0.35);";

			widget.UpdateCss(css, "FrameAppearance");
		}
	}
}
