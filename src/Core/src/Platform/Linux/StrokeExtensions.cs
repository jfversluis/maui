using System.Globalization;
using System.Text;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform
{
	/// <summary>
	/// Renders <see cref="IBorderStroke"/> values with GTK CSS borders. CSS supports solid and
	/// dashed borders with per-corner radii, so rounded rectangles and ellipses are rendered exactly while
	/// other shapes, custom dash patterns, line caps, line joins and miter limits fall back to
	/// a rectangular border.
	/// </summary>
	public static class StrokeExtensions
	{
		public static void UpdateStrokeShape(this Gtk.Widget platformView, IBorderStroke border) =>
			platformView.UpdateBorderStroke(border);

		public static void UpdateStroke(this Gtk.Widget platformView, IBorderStroke border) =>
			platformView.UpdateBorderStroke(border);

		public static void UpdateStrokeThickness(this Gtk.Widget platformView, IBorderStroke border) =>
			platformView.UpdateBorderStroke(border);

		public static void UpdateStrokeDashPattern(this Gtk.Widget platformView, IBorderStroke border) =>
			platformView.UpdateBorderStroke(border);

		public static void UpdateStrokeDashOffset(this Gtk.Widget platformView, IBorderStroke border) { }

		public static void UpdateStrokeMiterLimit(this Gtk.Widget platformView, IBorderStroke border) { }

		public static void UpdateStrokeLineCap(this Gtk.Widget platformView, IBorderStroke border) { }

		public static void UpdateStrokeLineJoin(this Gtk.Widget platformView, IBorderStroke border) { }

		internal static void UpdateBorderStroke(this Gtk.Widget platformView, IBorderStroke border)
		{
			var css = new StringBuilder();
			var thickness = border.StrokeThickness;
			var color = (border.Stroke as SolidPaint)?.Color;

			if (thickness > 0 && color is not null)
			{
				var style = border.StrokeDashPattern is { Length: > 0 } ? "dashed" : "solid";
				css.Append(CultureInfo.InvariantCulture, $"border: {WidgetCssExtensions.CssPx(thickness)} {style} {color.ToCssColor()}; ");
			}
			else
			{
				css.Append("border: none; ");
			}

			if (border.Shape is IRoundRectangle roundRectangle)
			{
				var radius = roundRectangle.CornerRadius;
				css.Append(CultureInfo.InvariantCulture,
					$"border-radius: {WidgetCssExtensions.CssPx(radius.TopLeft)} {WidgetCssExtensions.CssPx(radius.TopRight)} {WidgetCssExtensions.CssPx(radius.BottomRight)} {WidgetCssExtensions.CssPx(radius.BottomLeft)}; ");
			}
			else if (IsEllipse(border.Shape))
			{
				css.Append("border-radius: 50%; ");
			}
			else
			{
				css.Append("border-radius: 0; ");
			}

			platformView.UpdateCss(css.ToString(), nameof(IBorderStroke.Stroke));
		}

		// Core cannot reference the Controls Ellipse shape, so recognise it by its path: only curves, no lines.
		static bool IsEllipse(IShape? shape)
		{
			if (shape is null)
				return false;

			int curves = 0;
			foreach (var operation in shape.PathForBounds(new Rect(0, 0, 100, 100)).SegmentTypes)
			{
				if (operation == PathOperation.Cubic || operation == PathOperation.Quad || operation == PathOperation.Arc)
					curves++;
				else if (operation == PathOperation.Line)
					return false;
			}

			return curves > 0;
		}
	}
}
