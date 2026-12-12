using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	// TODO: Linux parity gaps: FlyoutBehavior.Flyout shows the flyout side by side with the
	// detail instead of as a light-dismiss overlay, and IsGestureEnabled is not applied (the
	// pane separator can always be dragged).
	public partial class FlyoutViewHandler : ViewHandler<IFlyoutView, Gtk.Paned>
	{
		const int DefaultFlyoutWidth = 320;

		protected override Gtk.Paned CreatePlatformView()
		{
			var paned = Gtk.Paned.New(Gtk.Orientation.Horizontal);
			paned.SetHexpand(true);
			paned.SetVexpand(true);
			paned.SetResizeStartChild(false);
			paned.SetShrinkStartChild(false);
			paned.SetResizeEndChild(true);
			paned.SetShrinkEndChild(false);
			paned.SetPosition(DefaultFlyoutWidth);
			return paned;
		}

		public override void PlatformArrange(Rect rect)
		{
			base.PlatformArrange(rect);

			// Only reached when this view is arranged by a parent layout panel; the pages then
			// cannot drive their own root layout, so arrange them in the pane bounds here.
			if (VirtualView is not IFlyoutView view)
				return;

			var flyoutWidth = 0d;
			if (PlatformView.GetStartChild() is { } start && start.GetVisible() && view.Flyout is IView flyout)
			{
				flyoutWidth = Math.Min(rect.Width, PlatformView.GetPosition());
				flyout.Measure(flyoutWidth, rect.Height);
				flyout.Arrange(new Rect(0, 0, flyoutWidth, rect.Height));
			}

			if (view.Detail is IView detail)
			{
				var detailWidth = Math.Max(0, rect.Width - flyoutWidth);
				detail.Measure(detailWidth, rect.Height);
				detail.Arrange(new Rect(0, 0, detailWidth, rect.Height));
			}
		}

		public static void MapFlyout(IFlyoutViewHandler handler, IFlyoutView flyoutView)
		{
			if (handler is not FlyoutViewHandler platformHandler || handler.MauiContext is null)
				return;

			platformHandler.PlatformView.SetStartChild(ToDetachedPlatform(platformHandler.PlatformView, flyoutView.Flyout, handler.MauiContext));
			platformHandler.UpdateFlyoutVisibility();
		}

		public static void MapDetail(IFlyoutViewHandler handler, IFlyoutView flyoutView)
		{
			if (handler is not FlyoutViewHandler platformHandler || handler.MauiContext is null)
				return;

			platformHandler.PlatformView.SetEndChild(ToDetachedPlatform(platformHandler.PlatformView, flyoutView.Detail, handler.MauiContext));
		}

		public static void MapIsPresented(IFlyoutViewHandler handler, IFlyoutView flyoutView) =>
			(handler as FlyoutViewHandler)?.UpdateFlyoutVisibility();

		public static void MapFlyoutBehavior(IFlyoutViewHandler handler, IFlyoutView flyoutView) =>
			(handler as FlyoutViewHandler)?.UpdateFlyoutVisibility();

		public static void MapFlyoutWidth(IFlyoutViewHandler handler, IFlyoutView flyoutView)
		{
			if (handler is not FlyoutViewHandler platformHandler)
				return;

			var width = flyoutView.FlyoutWidth > 0 ? flyoutView.FlyoutWidth : DefaultFlyoutWidth;
			platformHandler.PlatformView.SetPosition((int)Math.Round(width));
		}

		public static void MapIsGestureEnabled(IFlyoutViewHandler handler, IFlyoutView flyoutView)
		{
		}

		void UpdateFlyoutVisibility()
		{
			if (VirtualView is null || PlatformView.GetStartChild() is not Gtk.Widget flyout)
				return;

			var visible = VirtualView.FlyoutBehavior switch
			{
				FlyoutBehavior.Disabled => false,
				FlyoutBehavior.Locked => true,
				_ => VirtualView.IsPresented,
			};

			flyout.SetVisible(visible);
		}

		static Gtk.Widget? ToDetachedPlatform(Gtk.Paned paned, IView? view, IMauiContext mauiContext)
		{
			if (view is null)
				return null;

			var widget = (Gtk.Widget)view.ToPlatform(mauiContext);
			if (widget.GetParent() == paned)
				return widget;

			if (widget.GetParent() is LayoutPanel panel)
				panel.RemoveChild(widget);
			else if (widget.GetParent() is not null)
				widget.Unparent();

			widget.SetHexpand(true);
			widget.SetVexpand(true);
			return widget;
		}
	}
}
