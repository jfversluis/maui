using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ContentViewHandler : ViewHandler<IContentView, LayoutPanel>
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
			base.SetVirtualView(view);

			_ = PlatformView ?? throw new InvalidOperationException($"{nameof(PlatformView)} should have been set by base class.");
			_ = VirtualView ?? throw new InvalidOperationException($"{nameof(VirtualView)} should have been set by base class.");

			PlatformView.CrossPlatformLayout = VirtualView;
		}

		protected override void ConnectHandler(LayoutPanel platformView)
		{
			base.ConnectHandler(platformView);
			_rootLayoutDriver = new RootLayoutDriver(platformView, () => VirtualView, () => MauiContext?.CreateLogger<ContentViewHandler>());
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

		public static partial void MapContent(IContentViewHandler handler, IContentView page)
		{
			_ = handler.MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			if (handler.PlatformView is not LayoutPanel panel)
				return;

			Gtk.Widget? content = null;
			if (page.PresentedContent is IView view)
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

			// An externally managed panel is not laid out by MAUI again, so arrange replacement
			// content within the panel's current allocation.
			if (panel.IsExternallyManaged && panel.GetAllocatedWidth() is var width and > 0 && panel.GetAllocatedHeight() is var height and > 0)
			{
				panel.CrossPlatformMeasure(width, height);
				panel.CrossPlatformArrange(new Rect(0, 0, width, height));
			}

			LayoutPanel.InvalidateLayout(panel);
		}
	}
}
