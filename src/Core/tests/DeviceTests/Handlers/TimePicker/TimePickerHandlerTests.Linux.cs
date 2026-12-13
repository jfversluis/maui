using System;
using System.Threading.Tasks;
using Microsoft.Maui.DeviceTests.Stubs;
using Microsoft.Maui.Handlers;
using Xunit;

namespace Microsoft.Maui.DeviceTests
{
	public partial class TimePickerHandlerTests
	{
		[Fact(DisplayName = "Null Time Shows Empty Text")]
		public async Task NullTimeShowsEmptyText()
		{
			var timePicker = new TimePickerStub
			{
				Time = null
			};

			var text = await GetValueAsync(timePicker, handler => GetNativeTimePicker(handler).GetLabel());

			Assert.Equal(string.Empty, text);
		}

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
