using Microsoft.Maui.Handlers;
using Xunit;

namespace Microsoft.Maui.DeviceTests
{
	public partial class TextStyleHandlerTests<THandler, TStub>
	{
		protected bool GetNativeIsBold(THandler handler) =>
			GetNativeFont(handler).GetWeight() >= Pango.Weight.Bold;

		protected bool GetNativeIsItalic(THandler handler) =>
			GetNativeFont(handler).GetStyle() == Pango.Style.Italic;

		protected double GetNativeUnscaledFontSize(THandler handler, bool autoScalingEnabled) =>
			GetNativeFont(handler).GetSize() / (double)Pango.Constants.SCALE;

		// GTK resolves the widget's CSS font into its Pango context, which is what text is rendered with.
		protected Pango.FontDescription GetNativeFont(THandler handler)
		{
			var widget = Assert.IsAssignableFrom<Gtk.Widget>((handler as ElementHandler).PlatformView);
			return widget.GetPangoContext().GetFontDescription();
		}
	}
}
