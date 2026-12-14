using System.Threading.Tasks;
using Microsoft.Maui.DeviceTests.Stubs;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using Xunit;

namespace Microsoft.Maui.DeviceTests
{
	public partial class RefreshViewHandlerTests
	{
		[Fact(DisplayName = "Refresh Button Has An Accessible Name")]
		public async Task RefreshButtonHasAccessibleName()
		{
			var label = await GetValueAsync(new RefreshViewStub(), handler =>
				handler.PlatformView.FindDescendant<Gtk.Button>()?.GetAccessibleText(Gtk.AccessibleProperty.Label));

			Assert.Equal("Refresh", label);
		}

		Gtk.Spinner GetNativeRefreshIndicator(RefreshViewHandler refreshViewHandler) =>
			refreshViewHandler.PlatformView.FindDescendant<Gtk.Spinner>();

		bool GetPlatformIsRefreshing(RefreshViewHandler refreshViewHandler) =>
			GetNativeRefreshIndicator(refreshViewHandler)?.GetSpinning() ?? false;
	}
}
