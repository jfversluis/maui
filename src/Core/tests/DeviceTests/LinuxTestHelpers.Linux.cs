using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.DeviceTests
{
	static class LinuxTestHelpers
	{
		public static Color ToColor(this Gdk.RGBA rgba) =>
			new Color(rgba.Red, rgba.Green, rgba.Blue, rgba.Alpha);

		// Computed CSS foreground color of the widget's own style node.
		public static Color GetNativeForegroundColor(this Gtk.Widget widget)
		{
			widget.GetColor(out var rgba);
			return rgba.ToColor();
		}

		// GTK only recomputes styles of rooted widgets, so a Pango layout or computed style read from
		// an unattached widget keeps the values from before the last CSS update. Text properties the
		// Linux backend applies through CSS are therefore read from the widget's own stylesheet.
		public static double GetNativeLetterSpacing(this Gtk.Widget widget)
		{
			var match = Regex.Match(widget.GetCss(), @"letter-spacing:\s*(-?[\d.]+)px");
			return match.Success ? double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
		}

		public static double GetNativeLineHeight(this Gtk.Widget widget)
		{
			var match = Regex.Match(widget.GetCss(), @"line-height:\s*(-?[\d.]+)");
			return match.Success ? double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 1;
		}

		public static T FindDescendant<T>(this Gtk.Widget widget) where T : Gtk.Widget
		{
			for (var child = widget.GetFirstChild(); child is not null; child = child.GetNextSibling())
			{
				if (child is T match)
					return match;
				if (child.FindDescendant<T>() is { } nested)
					return nested;
			}

			return null;
		}

		public static NotSupportedException NoTextOrChatInputPurpose() =>
			new("GTK has no distinct text or chat input purpose; Keyboard.Text, Chat, Default and Plain all map to Gtk.InputPurpose.FreeForm (src/Core/src/Platform/Linux/TextAlignmentExtensions.cs).");
	}
}
