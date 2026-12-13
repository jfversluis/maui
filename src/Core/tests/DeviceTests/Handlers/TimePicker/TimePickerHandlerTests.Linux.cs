using System;
using System.Threading.Tasks;
using Microsoft.Maui.Handlers;
using Xunit;

namespace Microsoft.Maui.DeviceTests
{
	public partial class TimePickerHandlerTests
	{
		Gtk.Button GetNativeTimePicker(TimePickerHandler timePickerHandler) =>
			(Gtk.Button)timePickerHandler.PlatformView.GetFirstChild();

		async Task ValidateTime(ITimePicker timePickerStub, Action action = null)
		{
			var actual = await GetValueAsync(timePickerStub, handler =>
			{
				var native = GetNativeTimePicker(handler);
				action?.Invoke();

				return native.GetLabel();
			});

			var expected = timePickerStub.ToFormattedString();

			Assert.Equal(expected, actual);
		}
	}
}
