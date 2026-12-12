using System;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class SwipeItemViewHandler : ViewHandler<ISwipeItemView, Gtk.Widget>, ISwipeItemViewHandler
	{
		protected override Gtk.Widget CreatePlatformView()
		{
			if (VirtualView is null)
				throw new InvalidOperationException($"{nameof(VirtualView)} must be set to create a LayoutPanel");

			var panel = LayoutPanel.NewWithProperties([]);
			panel.AddCssClass("maui-swipe-item");
			return panel;
		}

		public override void SetVirtualView(IView view)
		{
			base.SetVirtualView(view);

			if (PlatformView is LayoutPanel panel)
				panel.CrossPlatformLayout = VirtualView;
		}

		protected override void ConnectHandler(Gtk.Widget platformView)
		{
			base.ConnectHandler(platformView);

			var click = Gtk.GestureClick.New();
			click.OnReleased += OnReleased;
			platformView.AddController(click);
		}

		protected override void DisconnectHandler(Gtk.Widget platformView)
		{
			if (platformView is LayoutPanel panel)
			{
				panel.CrossPlatformLayout = null;
				while (panel.GetFirstChild() is Gtk.Widget child)
					panel.RemoveChild(child);
			}

			base.DisconnectHandler(platformView);
		}

		void OnReleased(Gtk.GestureClick sender, Gtk.GestureClick.ReleasedSignalArgs args)
		{
			if (VirtualView is ISwipeItemView view && view.IsEnabled)
				view.OnInvoked();
		}

		public static void MapContent(ISwipeItemViewHandler handler, ISwipeItemView page)
		{
			_ = handler.MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			if (handler.PlatformView is not LayoutPanel panel)
				return;

			Gtk.Widget? content = page.PresentedContent is IView view ? (Gtk.Widget)view.ToPlatform(handler.MauiContext) : null;

			for (var child = panel.GetFirstChild(); child is not null;)
			{
				var next = child.GetNextSibling();
				if (child != content)
					panel.RemoveChild(child);
				child = next;
			}

			if (content is not null && content.GetParent() != panel)
			{
				if (content.GetParent() is LayoutPanel previousPanel)
					previousPanel.RemoveChild(content);
				else
					content.Unparent();

				panel.AddChild(content);
			}

			SwipeViewHandler.InvalidateSwipeItems(page);
		}

		public static void MapVisibility(ISwipeItemViewHandler handler, ISwipeItemView view)
		{
			handler.PlatformView.SetVisible(view.Visibility == Visibility.Visible);
			SwipeViewHandler.InvalidateSwipeItems(view);
		}
	}
}
