using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ShapeViewHandler : ViewHandler<IShapeView, Gtk.DrawingArea>
	{
		ShapeDrawable? _drawable;

		internal ShapeDrawable? Drawable => _drawable;

		protected override Gtk.DrawingArea CreatePlatformView()
		{
			var area = Gtk.DrawingArea.New();
			area.SetDrawable(() => _drawable);
			return area;
		}

		public static void MapBackground(IShapeViewHandler handler, IShapeView shapeView)
		{
			// ShapeDrawable paints Background when Fill is null; otherwise Background is the view background.
			if (shapeView.Background is not null && shapeView.Fill is not null)
				handler.PlatformView?.UpdateBackground(shapeView);

			handler.PlatformView?.QueueDraw();
		}

		public static void MapShape(IShapeViewHandler handler, IShapeView shapeView)
		{
			if (handler is ShapeViewHandler shapeViewHandler)
			{
				if (shapeViewHandler._drawable is null)
					shapeViewHandler._drawable = new ShapeDrawable(shapeView);
				else
					shapeViewHandler._drawable.UpdateShapeView(shapeView);
			}

			handler.PlatformView?.QueueDraw();
		}

		public static void MapFlowDirection(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);
		public static void MapAspect(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);
		public static void MapFill(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);
		public static void MapStroke(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);
		public static void MapStrokeThickness(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);
		public static void MapStrokeDashPattern(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);
		public static void MapStrokeDashOffset(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);
		public static void MapStrokeLineCap(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);
		public static void MapStrokeLineJoin(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);
		public static void MapStrokeMiterLimit(IShapeViewHandler handler, IShapeView shapeView) => Invalidate(handler);

		static void Invalidate(IShapeViewHandler handler) => handler.PlatformView?.QueueDraw();
	}
}
