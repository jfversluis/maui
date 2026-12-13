using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using Microsoft.Maui.Primitives;

namespace Microsoft.Maui.Handlers
{
	public abstract partial class ViewHandler<TVirtualView, TPlatformView> : IPlatformViewHandler
	{
		Gtk.Widget? IPlatformViewHandler.PlatformView => PlatformView;

		Gtk.Widget? IPlatformViewHandler.ContainerView => (Gtk.Widget?)ContainerView;

		public override void PlatformArrange(Rect rect)
		{
			var platformView = this.ToPlatform();
			if (platformView is null || VirtualView is not IView view)
				return;

			if (platformView.GetParent() is LayoutPanel panel)
				panel.ArrangeView(platformView, view, rect);

			// Layout panels have no native layout pass of their own; arrange their
			// cross-platform content relative to the panel origin.
			if (PlatformView is LayoutPanel { CrossPlatformLayout: not null } layoutPanel)
				layoutPanel.CrossPlatformArrange(new Rect(0, 0, rect.Width, rect.Height));
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			var platformView = this.ToPlatform();
			var view = VirtualView;
			if (platformView is null || view is null)
				return Size.Zero;

			if (PlatformView is LayoutPanel { CrossPlatformLayout: not null } layoutPanel)
				return layoutPanel.CrossPlatformMeasure(widthConstraint, heightConstraint);

			// Clear any size request so GTK reports the natural size, then restore it so the
			// widget is not re-allocated at its natural size.
			platformView.GetSizeRequest(out var requestWidth, out var requestHeight);
			platformView.SetSizeRequest(-1, -1);
			try
			{
				// GTK includes widget margins in its measurements. A host can set them to apply the
				// view's Margin, which MAUI adds to the desired size itself, so leave them out.
				var horizontalMargin = platformView.GetMarginStart() + platformView.GetMarginEnd();
				var verticalMargin = platformView.GetMarginTop() + platformView.GetMarginBottom();

				platformView.Measure(Gtk.Orientation.Horizontal, -1, out _, out var naturalWidth, out _, out _);
				double width = ResolveLength(naturalWidth - horizontalMargin, view.Width, view.MinimumWidth, view.MaximumWidth, widthConstraint);

				// Measure the height for the resolved width so wrapping widgets report their wrapped height.
				platformView.Measure(Gtk.Orientation.Vertical, (int)width + horizontalMargin, out _, out var naturalHeight, out _, out _);
				naturalHeight -= verticalMargin;
				double height = ResolveLength(naturalHeight, view.Height, view.MinimumHeight, view.MaximumHeight, heightConstraint);

				return new Size(width, height);
			}
			finally
			{
				platformView.SetSizeRequest(requestWidth, requestHeight);
			}
		}

		internal static double ResolveLength(double natural, double explicitLength, double minimum, double maximum, double constraint)
		{
			double length = Dimension.IsExplicitSet(explicitLength) ? explicitLength : natural;
			if (Dimension.IsMinimumSet(minimum))
				length = Math.Max(length, minimum);
			length = Math.Min(length, maximum);
			return Math.Max(0, Math.Min(length, constraint));
		}

		protected override void SetupContainer()
		{
		}

		protected override void RemoveContainer()
		{
		}
	}
}
