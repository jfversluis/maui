using System;
using System.Globalization;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests
{
	public partial class DatePickerHandlerTests
	{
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
