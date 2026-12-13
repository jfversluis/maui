using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests
{
	public partial class EditorHandlerTests
	{
		static Gtk.TextView GetNativeEditor(EditorHandler editorHandler) =>
			editorHandler.PlatformView;

		string GetNativeText(EditorHandler editorHandler)
		{
			var buffer = GetNativeEditor(editorHandler).GetBuffer();
			buffer.GetBounds(out var start, out var end);
			return buffer.GetText(start, end, false);
		}

		internal static void SetNativeText(EditorHandler editorHandler, string text) =>
			GetNativeEditor(editorHandler).GetBuffer().SetText(text, -1);

		internal static int GetCursorStartPosition(EditorHandler editorHandler)
		{
			var buffer = GetNativeEditor(editorHandler).GetBuffer();
			buffer.GetIterAtMark(out var iter, buffer.GetInsert());
			return iter.GetOffset();
		}

		internal static void UpdateCursorStartPosition(EditorHandler editorHandler, int position)
		{
			var buffer = GetNativeEditor(editorHandler).GetBuffer();
			buffer.GetIterAtOffset(out var iter, position);
			buffer.PlaceCursor(iter);
		}

		// Gtk.TextView has no placeholder; EditorHandler.MapPlaceholder is a no-op on Linux.
		string GetNativePlaceholderText(EditorHandler editorHandler) =>
			null;

		Color GetNativePlaceholderColor(EditorHandler editorHandler) =>
			throw new NotSupportedException("Gtk.TextView has no placeholder; EditorHandler.MapPlaceholderColor is a no-op on Linux.");

		bool GetNativeIsReadOnly(EditorHandler editorHandler) =>
			!GetNativeEditor(editorHandler).GetEditable();

		bool GetNativeIsTextPredictionEnabled(EditorHandler editorHandler) =>
			GetNativeEditor(editorHandler).GetInputHints().HasFlag(Gtk.InputHints.WordCompletion);

		bool GetNativeIsSpellCheckEnabled(EditorHandler editorHandler) =>
			GetNativeEditor(editorHandler).GetInputHints().HasFlag(Gtk.InputHints.Spellcheck);

		Color GetNativeTextColor(EditorHandler editorHandler) =>
			GetNativeEditor(editorHandler).GetNativeForegroundColor();

		Gtk.Align GetNativeVerticalTextAlignment(EditorHandler editorHandler) =>
			GetNativeEditor(editorHandler).GetValign();

		// A top-aligned multi-line editor fills its slot vertically and starts its text at the top.
		Gtk.Align GetNativeVerticalTextAlignment(TextAlignment textAlignment) => textAlignment switch
		{
			TextAlignment.Center => Gtk.Align.Center,
			TextAlignment.End => Gtk.Align.End,
			_ => Gtk.Align.Fill,
		};

		bool GetNativeIsNumericKeyboard(EditorHandler editorHandler) =>
			GetNativeEditor(editorHandler).GetInputPurpose() == Gtk.InputPurpose.Number;

		bool GetNativeIsEmailKeyboard(EditorHandler editorHandler) =>
			GetNativeEditor(editorHandler).GetInputPurpose() == Gtk.InputPurpose.Email;

		bool GetNativeIsTelephoneKeyboard(EditorHandler editorHandler) =>
			GetNativeEditor(editorHandler).GetInputPurpose() == Gtk.InputPurpose.Phone;

		bool GetNativeIsUrlKeyboard(EditorHandler editorHandler) =>
			GetNativeEditor(editorHandler).GetInputPurpose() == Gtk.InputPurpose.Url;

		bool GetNativeIsTextKeyboard(EditorHandler editorHandler) =>
			throw LinuxTestHelpers.NoTextOrChatInputPurpose();

		bool GetNativeIsChatKeyboard(EditorHandler editorHandler) =>
			throw LinuxTestHelpers.NoTextOrChatInputPurpose();
	}
}
