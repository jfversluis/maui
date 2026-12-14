#nullable disable
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Controls.Handlers.Items
{
	public abstract partial class ItemsViewHandler<TItemsView> : ViewHandler<TItemsView, Gtk.Widget> where TItemsView : ItemsView
	{
		CollectionViewController _controller;

		internal CollectionViewController Controller => _controller;

		protected override Gtk.Widget CreatePlatformView()
		{
			_controller = new CollectionViewController(VirtualView, MauiContext);
			return _controller.CreatePlatformView();
		}

		protected override void ConnectHandler(Gtk.Widget platformView)
		{
			base.ConnectHandler(platformView);
			if (platformView is Gtk.ScrolledWindow scrolledWindow)
				_controller?.Connect(scrolledWindow);
		}

		protected override void DisconnectHandler(Gtk.Widget platformView)
		{
			if (platformView is Gtk.ScrolledWindow scrolledWindow)
				_controller?.Disconnect(scrolledWindow);
			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint) =>
			_controller is not null
				? _controller.GetDesiredSize(widthConstraint, heightConstraint)
				: base.GetDesiredSize(widthConstraint, heightConstraint);

		internal virtual void UpdateItemsSource()
		{
			if (_controller is not null)
				CollectionViewController.MapItemsSource(_controller, VirtualView);
		}

		internal virtual void UpdateItemTemplate()
		{
			if (_controller is not null)
				CollectionViewController.MapItemTemplate(_controller, VirtualView);
		}

		internal virtual void UpdateScrollBarVisibility()
		{
			if (_controller is not null)
				CollectionViewController.MapScrollBarVisibility(_controller, VirtualView);
		}

		public static void MapItemsSource(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			handler.UpdateItemsSource();

		public static void MapHorizontalScrollBarVisibility(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			handler.UpdateScrollBarVisibility();

		public static void MapVerticalScrollBarVisibility(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			handler.UpdateScrollBarVisibility();

		public static void MapItemTemplate(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			handler.UpdateItemTemplate();

		internal virtual void UpdateEmptyView()
		{
			if (_controller is not null)
				CollectionViewController.MapEmptyView(_controller, VirtualView);
		}

		public static void MapEmptyView(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			handler.UpdateEmptyView();

		public static void MapEmptyViewTemplate(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			MapEmptyView(handler, itemsView);

		public static void MapFlowDirection(ItemsViewHandler<TItemsView> handler, ItemsView itemsView)
		{
			handler.PlatformView?.SetDirection(itemsView.FlowDirection == FlowDirection.RightToLeft ? Gtk.TextDirection.Rtl : Gtk.TextDirection.Ltr);
		}

		public static void MapIsVisible(ItemsViewHandler<TItemsView> handler, ItemsView itemsView)
		{
		}

		public static void MapItemsUpdatingScrollMode(ItemsViewHandler<TItemsView> handler, ItemsView itemsView)
		{
		}

		// The list's role depends on both its semantics and its accessibility exclusion, so
		// apply them together; otherwise the semantics mapper can restore a heading role on an excluded list.
		static void MapAccessibility(ItemsViewHandler<TItemsView> handler, ItemsView itemsView)
		{
			ViewHandler.MapSemantics(handler, itemsView);
			if (handler.Controller is { } controller)
				CollectionViewController.MapAccessibility(controller, itemsView);
		}
	}
}
