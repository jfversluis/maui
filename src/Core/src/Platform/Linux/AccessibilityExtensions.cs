using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Microsoft.Maui.Platform;

internal static partial class AccessibilityExtensions
{
	static readonly ConditionalWeakTable<Gtk.Widget, OriginalAccessibleRole> s_originalRoles = new();

	internal static void SetAccessibleText(this Gtk.Widget widget, Gtk.AccessibleProperty property, string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			widget.ResetProperty(property);
			return;
		}

		using var nativeValue = new GObject.Value(value);
		var properties = property;
		// SAFETY: The widget and value stay alive for the call, and GTK copies the
		// single property/value pair before returning.
		unsafe
		{
			gtk_accessible_update_property_value(
				widget.Handle.DangerousGetHandle(),
				1,
				&properties,
				nativeValue.Handle.DangerousGetHandle());
		}
	}

	internal static void SetHeading(this Gtk.Widget widget, bool isHeading)
	{
		if (isHeading)
		{
			s_originalRoles.GetValue(widget, current => new OriginalAccessibleRole(current.AccessibleRole));
			widget.AccessibleRole = Gtk.AccessibleRole.Heading;
		}
		else if (s_originalRoles.TryGetValue(widget, out var original))
		{
			widget.AccessibleRole = original.Role;
			s_originalRoles.Remove(widget);
		}
	}

	/// <safety>Pass a live GtkAccessible, <paramref name="count"/> properties and as many contiguous initialized GValues.</safety>
	[DllImport("libgtk-4.so.1")]
	static unsafe extern void gtk_accessible_update_property_value(nint accessible, int count, Gtk.AccessibleProperty* properties, nint values);

	sealed record OriginalAccessibleRole(Gtk.AccessibleRole Role);
}
