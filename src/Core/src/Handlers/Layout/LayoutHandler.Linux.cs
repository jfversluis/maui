using System;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class LayoutHandler : ViewHandler<ILayout, LayoutPanel>
	{
		RootLayoutDriver? _rootLayoutDriver;

		protected override LayoutPanel CreatePlatformView()
		{
			if (VirtualView is null)
				throw new InvalidOperationException($"{nameof(VirtualView)} must be set to create a LayoutPanel");

			return LayoutPanel.NewWithProperties([]);
		}

		public override void SetVirtualView(IView view)
		{
			var previous = ((IElementHandler)this).VirtualView;
			var replacing = previous is not null && previous != view;
			base.SetVirtualView(view);

			_ = PlatformView ?? throw new InvalidOperationException($"{nameof(PlatformView)} should have been set by base class.");
			_ = VirtualView ?? throw new InvalidOperationException($"{nameof(VirtualView)} should have been set by base class.");
			_ = MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			PlatformView.CrossPlatformLayout = VirtualView;

			RemoveAllChildren(PlatformView);
			foreach (var child in VirtualView.OrderByZIndex())
				PlatformView.AddChild((Gtk.Widget)child.ToPlatform(MauiContext));

			// The parent may keep arranging the element it still owns, which doesn't lay out a
			// replacement view, so lay the replacement out within the panel's current allocation.
			if (replacing && PlatformView.GetAllocatedWidth() is var width and > 0 && PlatformView.GetAllocatedHeight() is var height and > 0)
			{
				PlatformView.CrossPlatformMeasure(width, height);
				PlatformView.CrossPlatformArrange(new Rect(0, 0, width, height));
			}

			LayoutPanel.InvalidateLayout(PlatformView);
		}

		protected override void ConnectHandler(LayoutPanel platformView)
		{
			base.ConnectHandler(platformView);
			_rootLayoutDriver = new RootLayoutDriver(platformView, () => VirtualView, () => MauiContext?.CreateLogger<LayoutHandler>());
		}

		protected override void DisconnectHandler(LayoutPanel platformView)
		{
			_rootLayoutDriver?.Dispose();
			_rootLayoutDriver = null;
			platformView.CrossPlatformLayout = null;
			RemoveAllChildren(platformView);

			base.DisconnectHandler(platformView);
		}

		public void Add(IView child)
		{
			_ = PlatformView ?? throw new InvalidOperationException($"{nameof(PlatformView)} should have been set by base class.");
			_ = VirtualView ?? throw new InvalidOperationException($"{nameof(VirtualView)} should have been set by base class.");
			_ = MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			PlatformView.AddChild((Gtk.Widget)child.ToPlatform(MauiContext));
			ReorderChildren();
			LayoutPanel.InvalidateLayout(PlatformView);
		}

		public void Remove(IView child)
		{
			_ = PlatformView ?? throw new InvalidOperationException($"{nameof(PlatformView)} should have been set by base class.");

			if (child.Handler?.PlatformView is Gtk.Widget widget && widget.GetParent() == PlatformView)
			{
				PlatformView.RemoveChild(widget);
				LayoutPanel.InvalidateLayout(PlatformView);
			}
		}

		public void Clear()
		{
			RemoveAllChildren(PlatformView);
			if (PlatformView is not null)
				LayoutPanel.InvalidateLayout(PlatformView);
		}

		public void Insert(int index, IView child) => Add(child);

		public void Update(int index, IView child)
		{
			_ = PlatformView ?? throw new InvalidOperationException($"{nameof(PlatformView)} should have been set by base class.");
			_ = MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			var widget = (Gtk.Widget)child.ToPlatform(MauiContext);
			if (widget.GetParent() != PlatformView)
				PlatformView.AddChild(widget);

			ReorderChildren();
			LayoutPanel.InvalidateLayout(PlatformView);
		}

		public void UpdateZIndex(IView child) => ReorderChildren();

		public static partial void MapBackground(ILayoutHandler handler, ILayout layout) =>
			((LayoutPanel)handler.PlatformView).UpdateBackground(layout);

		void ReorderChildren()
		{
			if (PlatformView is null || VirtualView is null)
				return;

			// GTK draws children in sibling order, so keep that order aligned with ZIndex.
			Gtk.Widget? previous = null;
			foreach (var child in VirtualView.OrderByZIndex())
			{
				if (child.Handler?.PlatformView is not Gtk.Widget widget || widget.GetParent() != PlatformView)
					continue;

				widget.InsertAfter(PlatformView, previous);
				previous = widget;
			}
		}

		static void RemoveAllChildren(LayoutPanel platformView)
		{
			while (platformView.GetFirstChild() is Gtk.Widget child)
				platformView.RemoveChild(child);
		}
	}
}
