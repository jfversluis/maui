using System.Threading.Tasks;
using Microsoft.Maui.DeviceTests.Stubs;
using Microsoft.Maui.Handlers;
using Xunit;

namespace Microsoft.Maui.DeviceTests
{
	public partial class RadioButtonHandlerTests
	{
		[Fact(DisplayName = "Platform View Is Exposed As A Radio Button To Assistive Technologies")]
		public async Task PlatformViewHasRadioAccessibleRole()
		{
			var role = await GetValueAsync(new RadioButtonStub(), handler => GetNativeRadioButton(handler).AccessibleRole);

			Assert.Equal(Gtk.AccessibleRole.Radio, role);
		}

		Gtk.CheckButton GetNativeRadioButton(RadioButtonHandler radioButtonHandler) =>
			radioButtonHandler.PlatformView;

		bool GetNativeIsChecked(RadioButtonHandler radioButtonHandler) =>
			GetNativeRadioButton(radioButtonHandler).GetActive();
	}
}
