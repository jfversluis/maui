using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform.Gtk;

namespace Microsoft.Maui.Platform
{
	static class DrawingAreaExtensions
	{
		/// <summary>Draws <paramref name="getDrawable"/>'s current drawable with a Cairo-backed canvas.</summary>
		internal static void SetDrawable(this Gtk.DrawingArea drawingArea, System.Func<IDrawable?> getDrawable, System.Func<FlowDirection>? getFlowDirection = null)
		{
			drawingArea.SetDrawFunc((area, cr, width, height) =>
			{
				if (getDrawable() is not IDrawable drawable)
					return;

				if (getFlowDirection?.Invoke() == FlowDirection.RightToLeft)
				{
					cr.Translate(width, 0);
					cr.Scale(-1, 1);
				}

				var canvas = new CairoCanvas(cr)
				{
					DisplayScale = area.GetScaleFactor(),
				};
				drawable.Draw(canvas, new RectF(0, 0, width, height));
			});
		}
	}
}
