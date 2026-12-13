using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests
{
	public partial class SearchBarHandlerTests
	{
		static Gtk.SearchEntry GetNativeSearchBar(SearchBarHandler searchBarHandler) =>
			searchBarHandler.PlatformView;

		string GetNativeText(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetText();

		static void SetNativeText(SearchBarHandler searchBarHandler, string value) =>
			GetNativeSearchBar(searchBarHandler).SetText(value);

		static int GetCursorStartPosition(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetPosition();

		static void UpdateCursorStartPosition(SearchBarHandler searchBarHandler, int position) =>
			GetNativeSearchBar(searchBarHandler).SetPosition(position);

		Color GetNativeTextColor(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetNativeForegroundColor();

		string GetNativePlaceholder(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetPlaceholderText();

		double GetInputFieldHeight(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetHeight();

		bool GetNativeIsReadOnly(SearchBarHandler searchBarHandler) =>
			!GetNativeSearchBar(searchBarHandler).GetEditable();

		bool GetNativeIsTextPredictionEnabled(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetInputHints().HasFlag(Gtk.InputHints.WordCompletion);

		bool GetNativeIsSpellCheckEnabled(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetInputHints().HasFlag(Gtk.InputHints.Spellcheck);

		bool GetNativeIsNumericKeyboard(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetInputPurpose() == Gtk.InputPurpose.Number;

		bool GetNativeIsEmailKeyboard(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetInputPurpose() == Gtk.InputPurpose.Email;

		bool GetNativeIsTelephoneKeyboard(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetInputPurpose() == Gtk.InputPurpose.Phone;

		bool GetNativeIsUrlKeyboard(SearchBarHandler searchBarHandler) =>
			GetNativeSearchBar(searchBarHandler).GetInputPurpose() == Gtk.InputPurpose.Url;

		bool GetNativeIsTextKeyboard(SearchBarHandler searchBarHandler) =>
			throw LinuxTestHelpers.NoTextOrChatInputPurpose();

		bool GetNativeIsChatKeyboard(SearchBarHandler searchBarHandler) =>
			throw LinuxTestHelpers.NoTextOrChatInputPurpose();
	}
}
