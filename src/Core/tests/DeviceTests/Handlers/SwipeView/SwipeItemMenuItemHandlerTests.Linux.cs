using System.Threading.Tasks;
using Microsoft.Maui.DeviceTests.Stubs;
using Microsoft.Maui.Handlers;
using Xunit;
using static Microsoft.Maui.DeviceTests.AssertHelpers;

namespace Microsoft.Maui.DeviceTests
{
	[Category(TestCategory.SwipeView)]
	public class SwipeItemMenuItemHandlerTests : CoreHandlerTestBase
	{
		[Fact]
		public Task ActivatingDisabledItemDoesNotInvokeIt()
		{
			return InvokeOnMainThreadAsync(async () =>
			{
				var item = new SwipeItemMenuItemStub { Text = "Delete" };
				var button = Assert.IsType<Gtk.Button>(CreateHandler<SwipeItemMenuItemHandler>(item).PlatformView);

				// gtk_widget_activate only clicks realized buttons and emits "clicked" after a short press animation.
				await button.AttachAndRun(async () =>
				{
					button.Activate();
					await AssertEventually(() => item.InvokedCount == 1);

					item.IsEnabled = false;
					button.Activate();
					await Task.Delay(500);
					Assert.Equal(1, item.InvokedCount);
				});
			});
		}
	}
}
