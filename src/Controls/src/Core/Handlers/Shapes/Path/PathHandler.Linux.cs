#nullable disable
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Controls.Handlers
{
	public partial class PathHandler
	{
		public static void MapShape(IShapeViewHandler handler, Path path) => ShapeViewHandler.MapShape(handler, path);

		public static void MapData(IShapeViewHandler handler, Path path) => handler.PlatformView?.QueueDraw();

		public static void MapRenderTransform(IShapeViewHandler handler, Path path)
		{
			Matrix? matrix = path.RenderTransform?.Value;

			if (matrix is not null && handler is ShapeViewHandler shapeViewHandler)
				shapeViewHandler.Drawable?.UpdateRenderTransform(matrix.Value.ToMatrix3X2());

			handler.PlatformView?.QueueDraw();
		}
	}
}
