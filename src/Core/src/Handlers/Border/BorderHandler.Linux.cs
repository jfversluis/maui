using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class BorderHandler : ViewHandler<IBorderView, LayoutPanel>
	{
		RootLayoutDriver? _rootLayoutDriver;

		protected override LayoutPanel CreatePlatformView()
		{
			if (VirtualView is null)
				throw new InvalidOperationException($"{nameof(VirtualView)} must be set to create a LayoutPanel");

			var panel = LayoutPanel.NewWithProperties([]);
			panel.SetOverflow(Gtk.Overflow.Hidden);
			return panel;
		}

		public override void SetVirtualView(IView view)
		{
			base.SetVirtualView(view);

			_ = PlatformView ?? throw new InvalidOperationException($"{nameof(PlatformView)} should have been set by base class.");
			_ = VirtualView ?? throw new InvalidOperationException($"{nameof(VirtualView)} should have been set by base class.");

			PlatformView.CrossPlatformLayout = VirtualView;
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			if (VirtualView is not IBorderView border)
				return Size.Zero;

			// IBorderView.CrossPlatformMeasure replaces the constraints with the explicit size,
			// so measure the content here to keep the maximum size and parent constraints.
			var width = LayoutManager.ResolveConstraints(widthConstraint, border.Width, widthConstraint, border.MinimumWidth, border.MaximumWidth);
			var height = LayoutManager.ResolveConstraints(heightConstraint, border.Height, heightConstraint, border.MinimumHeight, border.MaximumHeight);
			var inset = border.Padding + border.StrokeThickness;
			var contentSize = Size.Zero;

			if (border.PresentedContent is IView content && !content.IsCollapsedForMeasure())
			{
				contentSize = content.Measure(
					Math.Max(0, width - inset.HorizontalThickness),
					Math.Max(0, height - inset.VerticalThickness));
			}

			return new Size(
				LayoutManager.ResolveConstraints(widthConstraint, border.Width, contentSize.Width + inset.HorizontalThickness, border.MinimumWidth, border.MaximumWidth),
				LayoutManager.ResolveConstraints(heightConstraint, border.Height, contentSize.Height + inset.VerticalThickness, border.MinimumHeight, border.MaximumHeight));
		}

		protected override void ConnectHandler(LayoutPanel platformView)
		{
			base.ConnectHandler(platformView);
			_rootLayoutDriver = new RootLayoutDriver(platformView, () => VirtualView, () => MauiContext?.CreateLogger<BorderHandler>());
		}

		protected override void DisconnectHandler(LayoutPanel platformView)
		{
			_rootLayoutDriver?.Dispose();
			_rootLayoutDriver = null;
			platformView.CrossPlatformLayout = null;

			while (platformView.GetFirstChild() is Gtk.Widget child)
				platformView.RemoveChild(child);

			base.DisconnectHandler(platformView);
		}

		static partial void UpdateContent(IBorderHandler handler)
		{
			_ = handler.MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			if (handler.PlatformView is not LayoutPanel panel)
				return;

			Gtk.Widget? content = null;
			if (handler.VirtualView.PresentedContent is IView view)
				content = (Gtk.Widget)view.ToPlatform(handler.MauiContext);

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

			LayoutPanel.InvalidateLayout(panel);
		}
	}
}
