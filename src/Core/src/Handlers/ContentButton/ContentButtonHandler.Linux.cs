using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ContentButtonHandler : ViewHandler<IContentButton, Gtk.Button>
	{
		protected override Gtk.Button CreatePlatformView()
		{
			var panel = LayoutPanel.NewWithProperties([]);
			var button = Gtk.Button.New();
			button.SetChild(panel);
			// The cross-platform layout applies Padding, so the native button adds none.
			button.UpdateCss("padding: 0;");
			return button;
		}

		protected override void ConnectHandler(Gtk.Button platformView)
		{
			if (platformView.GetChild() is not LayoutPanel panel)
				throw new InvalidOperationException(NativeViewRequiredMessage);

			base.ConnectHandler(platformView);
			panel.CrossPlatformLayout = VirtualView;
			platformView.OnClicked += OnClicked;
		}

		protected override void DisconnectHandler(Gtk.Button platformView)
		{
			platformView.OnClicked -= OnClicked;
			if (platformView.GetChild() is LayoutPanel panel)
				panel.CrossPlatformLayout = null;
			base.DisconnectHandler(platformView);
		}

		void OnClicked(Gtk.Button sender, EventArgs args)
		{
			if (VirtualView is not { } button)
				return;

			button.Pressed();
			if (IsConnectedTo(this, button))
				button.Clicked();
			if (IsConnectedTo(this, button))
				button.Released();
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			if (VirtualView is not { } button)
				return Size.Zero;

			var size = button.CrossPlatformMeasure(widthConstraint, heightConstraint);
			return new Size(
				Layouts.LayoutManager.ResolveConstraints(widthConstraint, button.Width, size.Width, button.MinimumWidth, button.MaximumWidth),
				Layouts.LayoutManager.ResolveConstraints(heightConstraint, button.Height, size.Height, button.MinimumHeight, button.MaximumHeight));
		}

		public override void PlatformArrange(Rect rect)
		{
			base.PlatformArrange(rect);
			VirtualView?.CrossPlatformArrange(new Rect(0, 0, rect.Width, rect.Height));
		}

		public static partial void MapContent(IContentButtonHandler handler, IContentButton button)
		{
			if (handler.PlatformView?.GetChild() is not LayoutPanel panel || handler.MauiContext is not { } context)
				return;

			while (panel.GetFirstChild() is Gtk.Widget child)
				panel.RemoveChild(child);

			if (button.PresentedContent is { } content)
				panel.AddChild(content.ToPlatform(context));

			LayoutPanel.InvalidateLayout(panel);
		}

		public static partial void MapBackground(IContentButtonHandler handler, IContentButton button) =>
			handler.PlatformView?.UpdateBackground(button);

		public static partial void MapIsEnabled(IContentButtonHandler handler, IContentButton button) =>
			handler.PlatformView?.UpdateIsEnabled(button);

		public static partial void MapPadding(IContentButtonHandler handler, IContentButton button)
		{
			if (handler.PlatformView?.GetChild() is LayoutPanel panel)
				LayoutPanel.InvalidateLayout(panel);
		}

		public static partial void MapStrokeColor(IContentButtonHandler handler, IContentButton button) =>
			handler.PlatformView?.UpdateStrokeColor(button);

		public static partial void MapStrokeThickness(IContentButtonHandler handler, IContentButton button) =>
			handler.PlatformView?.UpdateStrokeThickness(button);

		public static partial void MapCornerRadius(IContentButtonHandler handler, IContentButton button) =>
			handler.PlatformView?.UpdateCornerRadius(button);
	}
}
