namespace Microsoft.Maui.Platform;

internal static class TextAlignmentExtensions
{
	internal static float ToXAlign(this TextAlignment alignment, bool isRightToLeft = false) => alignment switch
	{
		TextAlignment.Center => 0.5f,
		TextAlignment.End => isRightToLeft ? 0f : 1f,
		_ => isRightToLeft ? 1f : 0f,
	};

	internal static float ToYAlign(this TextAlignment alignment) => alignment switch
	{
		TextAlignment.Start => 0f,
		TextAlignment.End => 1f,
		_ => 0.5f,
	};

	internal static Gtk.Align ToGtkAlign(this TextAlignment alignment) => alignment switch
	{
		TextAlignment.Start => Gtk.Align.Start,
		TextAlignment.End => Gtk.Align.End,
		_ => Gtk.Align.Center,
	};

	internal static string? ToCssTextDecoration(this TextDecorations decorations)
	{
		var underline = (decorations & TextDecorations.Underline) != 0;
		var strikethrough = (decorations & TextDecorations.Strikethrough) != 0;
		return (underline, strikethrough) switch
		{
			(true, true) => "text-decoration: underline line-through;",
			(true, false) => "text-decoration: underline;",
			(false, true) => "text-decoration: line-through;",
			_ => null,
		};
	}

	internal static Gtk.InputPurpose ToInputPurpose(this Keyboard? keyboard)
	{
		if (keyboard == Keyboard.Numeric)
			return Gtk.InputPurpose.Number;
		if (keyboard == Keyboard.Telephone)
			return Gtk.InputPurpose.Phone;
		if (keyboard == Keyboard.Email)
			return Gtk.InputPurpose.Email;
		if (keyboard == Keyboard.Url)
			return Gtk.InputPurpose.Url;
		return Gtk.InputPurpose.FreeForm;
	}
}
