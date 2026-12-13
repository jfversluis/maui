using System;
using System.Threading.Tasks;
using Microsoft.Maui.DeviceTests.Stubs;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Xunit;

namespace Microsoft.Maui.DeviceTests
{
	public partial class EditorHandlerTests
	{
		[Theory(DisplayName = "Short Text Measures As One Line At The Available Width")]
		[InlineData("I am disabled")]
		[InlineData("")]
		public async Task ShortTextMeasuresAsOneLine(string text)
		{
			var size = await InvokeOnMainThreadAsync(() =>
			{
				var handler = CreateHandler(new EditorStub { Text = text, Placeholder = "Placeholder", Width = Primitives.Dimension.Unset, Height = Primitives.Dimension.Unset });
				var lineHeight = MeasureLine(handler.PlatformView, "Placeholder");
				return (handler.GetDesiredSize(400, double.PositiveInfinity), lineHeight);
			});

			Assert.True(size.Item1.Height < size.lineHeight * 1.5, $"Expected one line ({size.lineHeight}) but measured {size.Item1}");
			Assert.True(size.Item1.Width <= 400);
		}

		[Fact(DisplayName = "Long Text Wraps At The Width Constraint")]
		public async Task LongTextWrapsAtWidthConstraint()
		{
			var text = string.Join(" ", System.Linq.Enumerable.Repeat("wrapping", 30));
			var size = await InvokeOnMainThreadAsync(() =>
			{
				var handler = CreateHandler(new EditorStub { Text = text, Width = Primitives.Dimension.Unset, Height = Primitives.Dimension.Unset });
				var lineHeight = MeasureLine(handler.PlatformView, "wrapping");
				return (handler.GetDesiredSize(200, double.PositiveInfinity), lineHeight);
			});

			Assert.Equal(200, size.Item1.Width);
			Assert.True(size.Item1.Height > size.lineHeight * 2, $"Expected wrapped lines but measured {size.Item1}");
			Assert.True(size.Item1.Height < size.lineHeight * 30, $"Expected word wrapping but measured {size.Item1}");
		}

		static int MeasureLine(Gtk.TextView textView, string text)
		{
			using var layout = textView.CreatePangoLayout(text);
			layout.GetPixelSize(out _, out var height);
			return height;
		}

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
