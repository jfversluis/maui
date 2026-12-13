#nullable disable
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Controls.Handlers
{
	public partial class PolylineHandler
	{
		protected override void ConnectHandler(Gtk.DrawingArea platformView)
		{
			if (VirtualView is Polyline polyline)
			{
				UpdatePointsSubscription(polyline.Points);
			}

			base.ConnectHandler(platformView);
		}

		protected override void DisconnectHandler(Gtk.DrawingArea platformView)
		{
			ClearPointsSubscription();

			base.DisconnectHandler(platformView);
		}

		public static void MapShape(IShapeViewHandler handler, Polyline polyline) => ShapeViewHandler.MapShape(handler, polyline);

		public static void MapPoints(IShapeViewHandler handler, Polyline polyline)
		{
			if (handler is PolylineHandler polylineHandler)
			{
				polylineHandler.UpdatePointsSubscription(polyline.Points);
			}

			handler.PlatformView?.QueueDraw();
		}

		public static void MapFillRule(IShapeViewHandler handler, Polyline polyline)
		{
			if (handler is ShapeViewHandler shapeViewHandler)
				shapeViewHandler.Drawable?.UpdateWindingMode(polyline.FillRule == FillRule.EvenOdd ? WindingMode.EvenOdd : WindingMode.NonZero);

			handler.PlatformView?.QueueDraw();
		}
	}
}
