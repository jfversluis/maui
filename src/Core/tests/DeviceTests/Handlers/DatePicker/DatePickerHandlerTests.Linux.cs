using System;
using System.Globalization;
using Microsoft.Maui.Graphics;
using System.Threading.Tasks;
using Microsoft.Maui.DeviceTests.Stubs;
using Microsoft.Maui.Handlers;
using Xunit;

namespace Microsoft.Maui.DeviceTests
{
	public partial class DatePickerHandlerTests
	{
		[Fact(DisplayName = "Null Date Shows Empty Text")]
		public async Task NullDateShowsEmptyText()
		{
			var datePicker = new DatePickerStub
			{
				Date = null,
				Format = "d"
			};

			var text = await GetValueAsync(datePicker, handler => GetNativeDatePicker(handler).GetLabel());

			Assert.Equal(string.Empty, text);
		}

		Gtk.Button GetNativeDatePicker(DatePickerHandler datePickerHandler) =>
			(Gtk.Button)datePickerHandler.PlatformView.GetFirstChild();

		DateTime? GetNativeDate(DatePickerHandler datePickerHandler)
		{
			var label = GetNativeDatePicker(datePickerHandler).GetLabel();
			var format = datePickerHandler.VirtualView.Format;

			if (string.IsNullOrEmpty(format))
				format = "d";

			return DateTime.TryParseExact(label, format, CultureInfo.CurrentCulture, DateTimeStyles.None, out var date)
				? date
				: null;
		}

		Color GetNativeTextColor(DatePickerHandler datePickerHandler) =>
			GetNativeDatePicker(datePickerHandler).GetNativeForegroundColor();
	}
}
