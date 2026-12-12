using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ScrollViewHandler : ViewHandler<IScrollView, Gtk.ScrolledWindow>, ICrossPlatformLayout
	{
		LayoutPanel? _contentPanel;
		Gtk.Adjustment? _horizontalAdjustment;
		Gtk.Adjustment? _verticalAdjustment;
		ScrollToRequest? _pendingScrollToRequest;
		bool _applyingScroll;

		protected override Gtk.ScrolledWindow CreatePlatformView()
		{
			var scrolledWindow = Gtk.ScrolledWindow.New();
			scrolledWindow.SetPropagateNaturalWidth(false);
			scrolledWindow.SetPropagateNaturalHeight(false);

			// The content panel is laid out by this handler from PlatformArrange.
			_contentPanel = LayoutPanel.NewWithProperties([]);
			_contentPanel.CrossPlatformLayout = this;
			scrolledWindow.SetChild(_contentPanel);

			return scrolledWindow;
		}

		protected override void ConnectHandler(Gtk.ScrolledWindow platformView)
		{
			base.ConnectHandler(platformView);

			_horizontalAdjustment = platformView.GetHadjustment();
			_verticalAdjustment = platformView.GetVadjustment();
			_horizontalAdjustment.OnValueChanged += OnAdjustmentValueChanged;
			_verticalAdjustment.OnValueChanged += OnAdjustmentValueChanged;
			_horizontalAdjustment.OnChanged += OnAdjustmentChanged;
			_verticalAdjustment.OnChanged += OnAdjustmentChanged;
		}

		protected override void DisconnectHandler(Gtk.ScrolledWindow platformView)
		{
			if (_horizontalAdjustment is not null)
			{
				_horizontalAdjustment.OnValueChanged -= OnAdjustmentValueChanged;
				_horizontalAdjustment.OnChanged -= OnAdjustmentChanged;
			}

			if (_verticalAdjustment is not null)
			{
				_verticalAdjustment.OnValueChanged -= OnAdjustmentValueChanged;
				_verticalAdjustment.OnChanged -= OnAdjustmentChanged;
			}

			_horizontalAdjustment = null;
			_verticalAdjustment = null;

			if (_pendingScrollToRequest is not null)
			{
				_pendingScrollToRequest = null;
				VirtualView?.ScrollFinished();
			}

			if (_contentPanel is not null)
			{
				while (_contentPanel.GetFirstChild() is Gtk.Widget child)
					_contentPanel.RemoveChild(child);
			}

			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			var view = VirtualView;
			if (view is null || _contentPanel is null)
				return Size.Zero;

			var measured = ((ICrossPlatformLayout)this).CrossPlatformMeasure(widthConstraint, heightConstraint);

			var width = ResolveLength(measured.Width, view.Width, view.MinimumWidth, view.MaximumWidth, widthConstraint);
			var height = ResolveLength(measured.Height, view.Height, view.MinimumHeight, view.MaximumHeight, heightConstraint);

			return new Size(width, height);
		}

		public override void PlatformArrange(Rect rect)
		{
			base.PlatformArrange(rect);

			if (_contentPanel is null || VirtualView is null)
				return;

			var orientation = VirtualView.Orientation;
			var scrollsHorizontally = orientation is ScrollOrientation.Horizontal or ScrollOrientation.Both;
			var scrollsVertically = orientation is ScrollOrientation.Vertical or ScrollOrientation.Both;

			var measured = ((ICrossPlatformLayout)this).CrossPlatformMeasure(
				scrollsHorizontally ? double.PositiveInfinity : rect.Width,
				scrollsVertically ? double.PositiveInfinity : rect.Height);

			var extentWidth = scrollsHorizontally ? Math.Max(rect.Width, measured.Width) : rect.Width;
			var extentHeight = scrollsVertically ? Math.Max(rect.Height, measured.Height) : rect.Height;

			// The viewport derives the scrollable extent from the content's size request.
			_contentPanel.SetSizeRequest((int)Math.Ceiling(extentWidth), (int)Math.Ceiling(extentHeight));
			_contentPanel.CrossPlatformArrange(new Rect(0, 0, extentWidth, extentHeight));
		}

		public static void MapContent(IScrollViewHandler handler, IScrollView scrollView)
		{
			if (handler is not ScrollViewHandler { _contentPanel: { } panel } || handler.MauiContext is null)
				return;

			Gtk.Widget? content = null;
			if (scrollView.PresentedContent is IView view)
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

			LayoutPanel.InvalidateLayout(handler.PlatformView);
		}

		public static void MapHorizontalScrollBarVisibility(IScrollViewHandler handler, IScrollView scrollView) =>
			UpdateScrollPolicy(handler.PlatformView, scrollView);

		public static void MapVerticalScrollBarVisibility(IScrollViewHandler handler, IScrollView scrollView) =>
			UpdateScrollPolicy(handler.PlatformView, scrollView);

		public static void MapOrientation(IScrollViewHandler handler, IScrollView scrollView)
		{
			UpdateScrollPolicy(handler.PlatformView, scrollView);
			LayoutPanel.InvalidateLayout(handler.PlatformView);
		}

		/// <summary>
		/// The content size is derived from the arranged content in <see cref="PlatformArrange(Rect)"/>.
		/// </summary>
		public static void MapContentSize(IScrollViewHandler handler, IScrollView scrollView) =>
			LayoutPanel.InvalidateLayout(handler.PlatformView);

		public static void MapRequestScrollTo(IScrollViewHandler handler, IScrollView scrollView, object? args)
		{
			if (args is not ScrollToRequest request || handler is not ScrollViewHandler scrollViewHandler)
				return;

			scrollViewHandler._pendingScrollToRequest = null;

			if (!scrollViewHandler.TryApplyScrollTo(request))
				scrollViewHandler._pendingScrollToRequest = request;
		}

		// GTK adjustments have no animated scrolling API, so every request is applied instantly.
		bool TryApplyScrollTo(ScrollToRequest request)
		{
			if (_horizontalAdjustment is null || _verticalAdjustment is null || VirtualView is null)
				return true;

			var maxHorizontal = GetScrollableLength(_horizontalAdjustment);
			var maxVertical = GetScrollableLength(_verticalAdjustment);

			// The content has not been allocated yet; retry once the adjustments know the extent.
			if ((request.HorizontalOffset > 0 && maxHorizontal <= 0) || (request.VerticalOffset > 0 && maxVertical <= 0))
				return false;

			_applyingScroll = true;
			try
			{
				_horizontalAdjustment.SetValue(Math.Clamp(request.HorizontalOffset, 0, Math.Max(0, maxHorizontal)));
				_verticalAdjustment.SetValue(Math.Clamp(request.VerticalOffset, 0, Math.Max(0, maxVertical)));
			}
			finally
			{
				_applyingScroll = false;
			}

			UpdateVirtualViewOffsets();
			VirtualView.ScrollFinished();
			return true;
		}

		static double GetScrollableLength(Gtk.Adjustment adjustment) =>
			adjustment.GetUpper() - adjustment.GetLower() - adjustment.GetPageSize();

		void OnAdjustmentChanged(Gtk.Adjustment sender, EventArgs args)
		{
			if (_pendingScrollToRequest is { } request && TryApplyScrollTo(request))
				_pendingScrollToRequest = null;
		}

		void OnAdjustmentValueChanged(Gtk.Adjustment sender, EventArgs args)
		{
			if (!_applyingScroll)
				UpdateVirtualViewOffsets();
		}

		void UpdateVirtualViewOffsets()
		{
			if (VirtualView is null || _horizontalAdjustment is null || _verticalAdjustment is null)
				return;

			VirtualView.HorizontalOffset = _horizontalAdjustment.GetValue();
			VirtualView.VerticalOffset = _verticalAdjustment.GetValue();
		}

		static void UpdateScrollPolicy(Gtk.ScrolledWindow scrolledWindow, IScrollView scrollView)
		{
			var orientation = scrollView.Orientation;
			var scrollsHorizontally = orientation is ScrollOrientation.Horizontal or ScrollOrientation.Both;
			var scrollsVertically = orientation is ScrollOrientation.Vertical or ScrollOrientation.Both;

			scrolledWindow.SetPolicy(
				ToPolicy(scrollsHorizontally, scrollView.HorizontalScrollBarVisibility),
				ToPolicy(scrollsVertically, scrollView.VerticalScrollBarVisibility));
		}

		// External keeps an axis programmatically scrollable without showing a scrollbar and
		// without making the scrolled window request the full content size.
		static Gtk.PolicyType ToPolicy(bool scrolls, ScrollBarVisibility visibility) =>
			!scrolls ? Gtk.PolicyType.External : visibility switch
			{
				ScrollBarVisibility.Always => Gtk.PolicyType.Always,
				ScrollBarVisibility.Never => Gtk.PolicyType.External,
				_ => Gtk.PolicyType.Automatic,
			};

		Size ICrossPlatformLayout.CrossPlatformMeasure(double widthConstraint, double heightConstraint)
		{
			var scrollView = VirtualView;
			var padding = scrollView.Padding;
			var presentedContent = scrollView.PresentedContent;

			if (presentedContent is null)
				return new Size(padding.HorizontalThickness, padding.VerticalThickness);

			var result = (scrollView as ICrossPlatformLayout).CrossPlatformMeasure(
				widthConstraint - padding.HorizontalThickness,
				heightConstraint - padding.VerticalThickness);

			var fullSize = new Size(result.Width + padding.HorizontalThickness, result.Height + padding.VerticalThickness);

			if (double.IsInfinity(widthConstraint))
				widthConstraint = fullSize.Width;

			if (double.IsInfinity(heightConstraint))
				heightConstraint = fullSize.Height;

			return fullSize.AdjustForFill(new Rect(0, 0, widthConstraint, heightConstraint), presentedContent);
		}

		Size ICrossPlatformLayout.CrossPlatformArrange(Rect bounds) =>
			(VirtualView as ICrossPlatformLayout).CrossPlatformArrange(bounds);
	}
}
