using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Microsoft.Maui.Platform;

internal static partial class AccessibilityExtensions
{
	static readonly ConditionalWeakTable<Gtk.Widget, OriginalAccessibleRole> s_originalRoles = new();

	// GTK has no public getter for accessible properties, so the applied text is
	// recorded to let callers read back what was handed to the accessibility tree.
	static readonly ConditionalWeakTable<Gtk.Widget, Dictionary<Gtk.AccessibleProperty, string>> s_accessibleText = new();

	internal static void SetAccessibleText(this Gtk.Widget widget, Gtk.AccessibleProperty property, string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			widget.ResetProperty(property);
			if (s_accessibleText.TryGetValue(widget, out var applied))
				applied.Remove(property);
			return;
		}

		s_accessibleText.GetOrCreateValue(widget)[property] = value;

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

	internal static void SetAccessibleDescriptionAndHint(this Gtk.Widget widget, string? description, string? hint)
	{
		if (GtkRuntime.SupportsAccessibleHelpText)
		{
			widget.SetAccessibleText(Gtk.AccessibleProperty.Description, description);
			widget.SetAccessibleText(Gtk.AccessibleProperty.HelpText, hint);
			return;
		}

		// GtkAccessibleProperty.HelpText was added in GTK 4.16. Keep the hint on
		// older runtimes without passing an unknown enum value to GTK.
		var combined = string.IsNullOrWhiteSpace(hint) ? description
			: string.IsNullOrWhiteSpace(description) ? hint
			: $"{description} — {hint}";
		widget.SetAccessibleText(Gtk.AccessibleProperty.Description, combined);
	}

	internal static string? GetAccessibleText(this Gtk.Widget widget, Gtk.AccessibleProperty property) =>
		s_accessibleText.TryGetValue(widget, out var applied) && applied.TryGetValue(property, out var value) ? value : null;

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
