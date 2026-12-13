using System;
using System.Threading.Tasks;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.DeviceTests
{
	public partial class HandlerTestBasement<THandler, TStub>
	{
		protected Task<Maui.Graphics.Rect> GetPlatformViewBounds(IViewHandler viewHandler)
		{
			var widget = viewHandler.VirtualView.ToPlatform();
			return widget.AttachAndRun(() => widget.GetPlatformViewBounds());
		}

		protected System.Numerics.Matrix4x4 GetViewTransform(IViewHandler viewHandler) =>
			viewHandler.VirtualView.GetViewTransform();

		protected Task<Maui.Graphics.Rect> GetBoundingBox(IViewHandler viewHandler)
		{
			var widget = viewHandler.VirtualView.ToPlatform();
			return widget.AttachAndRun(() => viewHandler.VirtualView.GetBoundingBox());
		}

		protected string GetAutomationId(IViewHandler viewHandler) =>
			((Gtk.Widget)viewHandler.PlatformView).GetName();

		protected string GetSemanticDescription(IViewHandler viewHandler) =>
			((Gtk.Widget)viewHandler.PlatformView).GetAccessibleText(Gtk.AccessibleProperty.Description);

		protected string GetSemanticHint(IViewHandler viewHandler)
		{
			var widget = (Gtk.Widget)viewHandler.PlatformView;
			return GtkRuntime.SupportsAccessibleHelpText
				? widget.GetAccessibleText(Gtk.AccessibleProperty.HelpText)
				: widget.GetAccessibleText(Gtk.AccessibleProperty.Description);
		}

		// GTK exposes headings as a role without a level, so any heading reads back as Level1.
		protected SemanticHeadingLevel GetSemanticHeading(IViewHandler viewHandler) =>
			((Gtk.Widget)viewHandler.PlatformView).AccessibleRole == Gtk.AccessibleRole.Heading
				? SemanticHeadingLevel.Level1
				: SemanticHeadingLevel.None;

		// GTK stores opacity as an 8-bit alpha (0.25 reads back as 64/255).
		protected double GetOpacity(IViewHandler viewHandler) =>
			Math.Round(((Gtk.Widget)viewHandler.PlatformView).GetOpacity(), 2);

		protected Visibility GetVisibility(IViewHandler viewHandler)
		{
			var widget = (Gtk.Widget)viewHandler.PlatformView;

			if (!widget.GetVisible())
				return Visibility.Collapsed;
			if (widget.GetOpacity() == 0)
				return Visibility.Hidden;
			return Visibility.Visible;
		}

		protected FlowDirection GetFlowDirection(IViewHandler viewHandler) =>
			((Gtk.Widget)viewHandler.PlatformView).GetDirection() == Gtk.TextDirection.Rtl
				? FlowDirection.RightToLeft
				: FlowDirection.LeftToRight;
	}
}
