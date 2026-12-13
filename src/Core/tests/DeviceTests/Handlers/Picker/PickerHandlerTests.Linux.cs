using System.Text.RegularExpressions;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.DeviceTests
{
	public partial class PickerHandlerTests
	{
		Gtk.DropDown GetNativePicker(PickerHandler pickerHandler) =>
			pickerHandler.PlatformView;

		// GTK has no API to read a computed text-align, so read the declaration from the
		// stylesheet loaded into the widget's own CSS provider.
		string GetNativeHorizontalTextAlignment(PickerHandler pickerHandler)
		{
			var match = Regex.Match(GetNativePicker(pickerHandler).GetCss(), @"text-align:\s*([a-z]+)");
			return match.Success ? match.Groups[1].Value : "start";
		}

		Gtk.Align GetNativeVerticalTextAlignment(PickerHandler pickerHandler) =>
			GetNativePicker(pickerHandler).GetValign();
	}
}
