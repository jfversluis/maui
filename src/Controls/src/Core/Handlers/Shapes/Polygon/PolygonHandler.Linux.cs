#nullable disable
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Controls.Handlers
{
	public partial class PolygonHandler
	{
		protected override void ConnectHandler(Gtk.DrawingArea platformView)
		{
			if (VirtualView is Polygon polygon)
			{
				UpdatePointsSubscription(polygon.Points);
			}

			base.ConnectHandler(platformView);
		}

		protected override void DisconnectHandler(Gtk.DrawingArea platformView)
		{
			ClearPointsSubscription();

			base.DisconnectHandler(platformView);
		}

		public static void MapShape(IShapeViewHandler handler, Polygon polygon) => ShapeViewHandler.MapShape(handler, polygon);

		public static void MapPoints(IShapeViewHandler handler, Polygon polygon)
		{
			if (handler is PolygonHandler polygonHandler)
			{
				polygonHandler.UpdatePointsSubscription(polygon.Points);
			}

			handler.PlatformView?.QueueDraw();
		}

		public static void MapFillRule(IShapeViewHandler handler, Polygon polygon)
		{
			if (handler is ShapeViewHandler shapeViewHandler)
				shapeViewHandler.Drawable?.UpdateWindingMode(polygon.FillRule == FillRule.EvenOdd ? WindingMode.EvenOdd : WindingMode.NonZero);

			handler.PlatformView?.QueueDraw();
		}
	}
}
