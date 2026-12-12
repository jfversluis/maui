#nullable disable
using System;
using Microsoft.Maui.Controls.Shapes;

namespace Microsoft.Maui.Controls.Handlers
{
	public partial class LineHandler
	{
		public static void MapX1(IShapeViewHandler handler, Line line) => handler.PlatformView?.QueueDraw();
		public static void MapY1(IShapeViewHandler handler, Line line) => handler.PlatformView?.QueueDraw();
		public static void MapX2(IShapeViewHandler handler, Line line) => handler.PlatformView?.QueueDraw();
		public static void MapY2(IShapeViewHandler handler, Line line) => handler.PlatformView?.QueueDraw();
	}
}