#nullable enable
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.DeviceTests
{
	public partial class PickerHandlerTests
	{
		Gtk.DropDown GetNativePicker(PickerHandler pickerHandler) =>
			pickerHandler.PlatformView;

		// The selected item is shown by a label inside the drop-down's button.
		float GetNativeHorizontalTextAlignment(PickerHandler pickerHandler) =>
			FindLabel(GetNativePicker(pickerHandler).GetFirstChild())?.GetXalign() ?? 0f;

		static Gtk.Label? FindLabel(Gtk.Widget? widget)
		{
			for (var child = widget?.GetFirstChild(); child is not null; child = child.GetNextSibling())
			{
				if (child is Gtk.Label label)
					return label;
				if (FindLabel(child) is { } match)
					return match;
			}
			return null;
		}

		Gtk.Align GetNativeVerticalTextAlignment(PickerHandler pickerHandler) =>
			GetNativePicker(pickerHandler).GetValign();
	}
}
