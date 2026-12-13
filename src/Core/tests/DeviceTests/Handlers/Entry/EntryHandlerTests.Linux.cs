using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.DeviceTests
{
	public partial class EntryHandlerTests
	{
		static Gtk.Entry GetNativeEntry(EntryHandler entryHandler) =>
			entryHandler.PlatformView;

		double GetNativeCharacterSpacing(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetNativeLetterSpacing();

		static string GetNativeText(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetText();

		internal static void SetNativeText(EntryHandler entryHandler, string text) =>
			GetNativeEntry(entryHandler).SetText(text);

		internal static int GetCursorStartPosition(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetPosition();

		internal static void UpdateCursorStartPosition(EntryHandler entryHandler, int position) =>
			GetNativeEntry(entryHandler).SetPosition(position);

		Color GetNativeTextColor(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetNativeForegroundColor();

		bool GetNativeIsPassword(EntryHandler entryHandler) =>
			!GetNativeEntry(entryHandler).GetVisibility();

		string GetNativePlaceholder(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetPlaceholderText();

		bool GetNativeIsTextPredictionEnabled(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetInputHints().HasFlag(Gtk.InputHints.WordCompletion);

		bool GetNativeIsSpellCheckEnabled(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetInputHints().HasFlag(Gtk.InputHints.Spellcheck);

		bool GetNativeIsReadOnly(EntryHandler entryHandler) =>
			!GetNativeEntry(entryHandler).GetEditable();

		bool GetNativeIsNumericKeyboard(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetInputPurpose() == Gtk.InputPurpose.Number;

		bool GetNativeIsEmailKeyboard(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetInputPurpose() == Gtk.InputPurpose.Email;

		bool GetNativeIsTelephoneKeyboard(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetInputPurpose() == Gtk.InputPurpose.Phone;

		bool GetNativeIsUrlKeyboard(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetInputPurpose() == Gtk.InputPurpose.Url;

		bool GetNativeIsTextKeyboard(EntryHandler entryHandler) =>
			throw LinuxTestHelpers.NoTextOrChatInputPurpose();

		bool GetNativeIsChatKeyboard(EntryHandler entryHandler) =>
			throw LinuxTestHelpers.NoTextOrChatInputPurpose();

		bool GetNativeClearButtonVisibility(EntryHandler entryHandler) =>
			!string.IsNullOrEmpty(GetNativeEntry(entryHandler).GetIconName(Gtk.EntryIconPosition.Secondary));

		float GetNativeHorizontalTextAlignment(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetAlignment();

		Gtk.Align GetNativeVerticalTextAlignment(EntryHandler entryHandler) =>
			GetNativeEntry(entryHandler).GetValign();

		Gtk.Align GetNativeVerticalTextAlignment(TextAlignment textAlignment) =>
			textAlignment.ToGtkAlign();
	}
}
