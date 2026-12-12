using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class GraphicsViewHandler : ViewHandler<IGraphicsView, Gtk.DrawingArea>
	{
		protected override Gtk.DrawingArea CreatePlatformView()
		{
			var area = Gtk.DrawingArea.New();
			area.SetDrawable(() => VirtualView?.Drawable, () => VirtualView?.FlowDirection ?? FlowDirection.LeftToRight);
			ConnectInteractions(area);
			return area;
		}

		public static void MapBackground(IGraphicsViewHandler handler, IGraphicsView graphicsView)
		{
			handler.PlatformView?.UpdateBackground(graphicsView);
			handler.PlatformView?.QueueDraw();
		}

		public static void MapDrawable(IGraphicsViewHandler handler, IGraphicsView graphicsView) =>
			handler.PlatformView?.QueueDraw();

		public static void MapFlowDirection(IGraphicsViewHandler handler, IGraphicsView graphicsView) =>
			handler.PlatformView?.QueueDraw();

		public static void MapInvalidate(IGraphicsViewHandler handler, IGraphicsView graphicsView, object? arg) =>
			handler.PlatformView?.QueueDraw();

		void ConnectInteractions(Gtk.DrawingArea area)
		{
			var click = Gtk.GestureClick.New();
			click.SetButton(0);
			click.OnPressed += (_, args) => VirtualView?.StartInteraction([new PointF((float)args.X, (float)args.Y)]);
			click.OnReleased += (_, args) => VirtualView?.EndInteraction([new PointF((float)args.X, (float)args.Y)], true);
			click.OnCancel += (_, _) => VirtualView?.CancelInteraction();
			area.AddController(click);

			var drag = Gtk.GestureDrag.New();
			drag.OnDragUpdate += (_, args) =>
			{
				drag.GetStartPoint(out var startX, out var startY);
				VirtualView?.DragInteraction([new PointF((float)(startX + args.OffsetX), (float)(startY + args.OffsetY))]);
			};
			area.AddController(drag);

			var motion = Gtk.EventControllerMotion.New();
			motion.OnEnter += (_, args) => VirtualView?.StartHoverInteraction([new PointF((float)args.X, (float)args.Y)]);
			motion.OnMotion += (_, args) => VirtualView?.MoveHoverInteraction([new PointF((float)args.X, (float)args.Y)]);
			motion.OnLeave += (_, _) => VirtualView?.EndHoverInteraction();
			area.AddController(motion);
		}
	}
}
