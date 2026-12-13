using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests
{
	public partial class PageHandlerTests
	{
		public Gtk.Widget GetNativePageContent(PageHandler handler) =>
			handler.PlatformView.GetFirstChild();
	}
}
