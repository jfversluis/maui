using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests
{
	public partial class RefreshViewHandlerTests
	{
		Gtk.Spinner GetNativeRefreshIndicator(RefreshViewHandler refreshViewHandler) =>
			refreshViewHandler.PlatformView.FindDescendant<Gtk.Spinner>();

		bool GetPlatformIsRefreshing(RefreshViewHandler refreshViewHandler) =>
			GetNativeRefreshIndicator(refreshViewHandler)?.GetSpinning() ?? false;
	}
}
