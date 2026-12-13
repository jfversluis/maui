using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class EditorHandler : ViewHandler<IEditor, Gtk.TextView>
	{
		Gtk.EventControllerFocus? _focusController;
		bool _updatingText;
		bool _pendingClear;
		Gtk.Label? _placeholder;

		protected override Gtk.TextView CreatePlatformView()
		{
			var textView = Gtk.TextView.New();
			textView.SetWrapMode(Gtk.WrapMode.WordChar);
			textView.SetAcceptsTab(false);
			return textView;
		}

		protected override void ConnectHandler(Gtk.TextView platformView)
		{
			base.ConnectHandler(platformView);
			platformView.GetBuffer().OnChanged += OnBufferChanged;
			_focusController = Gtk.EventControllerFocus.New();
			_focusController.OnLeave += OnFocusLeave;
			platformView.AddController(_focusController);
		}

		protected override void DisconnectHandler(Gtk.TextView platformView)
		{
			platformView.GetBuffer().OnChanged -= OnBufferChanged;
			_pendingClear = false;
			if (_focusController is not null)
			{
				_focusController.OnLeave -= OnFocusLeave;
				platformView.RemoveController(_focusController);
				_focusController = null;
			}
			base.DisconnectHandler(platformView);
		}

		void OnBufferChanged(Gtk.TextBuffer sender, System.EventArgs args)
		{
			UpdatePlaceholderVisibility();
			if (_updatingText || VirtualView is not { } editor)
				return;

			var text = GetText(sender);

			// Gtk.TextBuffer.SetText deletes the old text before inserting the new text, so
			// a cleared buffer may be followed by an insert in the same call. Report it only
			// if the buffer is still empty once the current operation is done.
			if (text.Length == 0 && !string.IsNullOrEmpty(editor.Text))
			{
				if (!_pendingClear)
				{
					_pendingClear = true;
					GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH, () =>
					{
						if (_pendingClear)
						{
							_pendingClear = false;
							if (((IPlatformViewHandler)this).PlatformView is Gtk.TextView platformView && ((IElementHandler)this).VirtualView is IEditor view)
								view.UpdateText(GetText(platformView.GetBuffer()));
						}
						return false;
					});
				}
				return;
			}

			_pendingClear = false;
			if (editor.MaxLength >= 0 && text.Length > editor.MaxLength)
			{
				SetBufferText(sender, text[..editor.MaxLength]);
				text = text[..editor.MaxLength];
			}
			editor.UpdateText(text);
		}

		void OnFocusLeave(Gtk.EventControllerFocus sender, System.EventArgs args) =>
			VirtualView?.Completed();

		public static void MapText(IViewHandler handler, IEditor editor)
		{
			if (handler is not EditorHandler { PlatformView: { } platformView } editorHandler)
				return;

			var buffer = platformView.GetBuffer();
			var text = editor.Text.TrimToMaxLength(editor.MaxLength) ?? string.Empty;

			// The text is clipped to the max length, which is reported back like typed text is.
			if (editor.Text is { } current && current != text)
				editor.UpdateText(text);

			if (GetText(buffer) != text)
				editorHandler.SetBufferText(buffer, text);
		}

		public static void MapTextColor(IViewHandler handler, IEditor editor) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateTextColor(editor);

		public static void MapPlaceholder(IViewHandler handler, IEditor editor) =>
			(handler as EditorHandler)?.UpdatePlaceholder(editor);

		public static void MapPlaceholderColor(IViewHandler handler, IEditor editor) =>
			(handler as EditorHandler)?.UpdatePlaceholderColor(editor);

		// Gtk.TextView has no placeholder, so overlay a label that ignores input at the text origin.
		void UpdatePlaceholder(IEditor editor)
		{
			if (((IPlatformViewHandler)this).PlatformView is not Gtk.TextView platformView)
				return;

			if (_placeholder is null)
			{
				if (string.IsNullOrEmpty(editor.Placeholder))
					return;

				_placeholder = Gtk.Label.New(null);
				_placeholder.SetCanTarget(false);
				_placeholder.SetCanFocus(false);
				_placeholder.SetXalign(0);
				_placeholder.SetWrap(true);
				_placeholder.SetWrapMode(Pango.WrapMode.WordChar);
				platformView.AddOverlay(_placeholder, 0, 0);
				UpdatePlaceholderColor(editor);
			}

			_placeholder.SetText(editor.Placeholder ?? string.Empty);
			UpdatePlaceholderVisibility();
		}

		void UpdatePlaceholderColor(IEditor editor)
		{
			if (_placeholder is null)
				return;

			if (editor.PlaceholderColor is { } color)
			{
				_placeholder.RemoveCssClass("dim-label");
				_placeholder.UpdateCss($"color: {color.ToCssColor()};");
			}
			else
			{
				_placeholder.AddCssClass("dim-label");
				_placeholder.UpdateCss(null);
			}
		}

		void UpdatePlaceholderVisibility()
		{
			if (_placeholder is not null && ((IPlatformViewHandler)this).PlatformView is Gtk.TextView platformView)
				_placeholder.SetVisible(!string.IsNullOrEmpty((((IElementHandler)this).VirtualView as IEditor)?.Placeholder) && platformView.GetBuffer().GetCharCount() == 0);
		}

		public static void MapCharacterSpacing(IViewHandler handler, IEditor editor) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateCharacterSpacing(editor);

		public static void MapMaxLength(IViewHandler handler, IEditor editor)
		{
			if (editor.MaxLength >= 0 && (editor.Text?.Length ?? 0) > editor.MaxLength)
				editor.UpdateText(editor.Text![..editor.MaxLength]);
		}

		public static void MapIsTextPredictionEnabled(IEditorHandler handler, IEditor editor) =>
			UpdateInputHints(handler, editor);

		public static void MapIsSpellCheckEnabled(IEditorHandler handler, IEditor editor) =>
			UpdateInputHints(handler, editor);

		public static void MapFont(IViewHandler handler, IEditor editor) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateFont(editor, handler.GetRequiredService<IFontManager>());

		public static void MapIsReadOnly(IViewHandler handler, IEditor editor)
		{
			if (handler.PlatformView is not Gtk.TextView platformView)
				return;

			platformView.SetEditable(!editor.IsReadOnly);
			platformView.SetCursorVisible(!editor.IsReadOnly);
		}

		public static void MapTextColor(IEditorHandler handler, IEditor editor) =>
			handler.PlatformView?.UpdateTextColor(editor);

		public static void MapHorizontalTextAlignment(IEditorHandler handler, IEditor editor) =>
			handler.PlatformView?.SetJustification(editor.HorizontalTextAlignment switch
			{
				TextAlignment.Center => Gtk.Justification.Center,
				TextAlignment.End => Gtk.Justification.Right,
				_ => Gtk.Justification.Left,
			});

		public static void MapVerticalTextAlignment(IEditorHandler handler, IEditor editor) =>
			handler.PlatformView?.SetValign(editor.VerticalTextAlignment switch
			{
				TextAlignment.Center => Gtk.Align.Center,
				TextAlignment.End => Gtk.Align.End,
				_ => Gtk.Align.Fill,
			});

		public static void MapKeyboard(IEditorHandler handler, IEditor editor) =>
			handler.PlatformView?.SetInputPurpose(editor.Keyboard.ToInputPurpose());

		public static void MapCursorPosition(IEditorHandler handler, ITextInput editor)
		{
			if (handler.PlatformView is not { } platformView)
				return;

			var buffer = platformView.GetBuffer();
			buffer.GetIterAtOffset(out var iter, System.Math.Clamp(editor.CursorPosition, 0, buffer.GetCharCount()));
			buffer.PlaceCursor(iter);
		}

		public static void MapSelectionLength(IEditorHandler handler, ITextInput editor)
		{
			if (handler.PlatformView is not { } platformView || editor.SelectionLength <= 0)
				return;

			var buffer = platformView.GetBuffer();
			var length = buffer.GetCharCount();
			var start = System.Math.Clamp(editor.CursorPosition, 0, length);
			buffer.GetIterAtOffset(out var startIter, start);
			buffer.GetIterAtOffset(out var endIter, System.Math.Clamp(start + editor.SelectionLength, 0, length));
			buffer.SelectRange(startIter, endIter);
		}

		static string GetText(Gtk.TextBuffer buffer)
		{
			buffer.GetStartIter(out var start);
			buffer.GetEndIter(out var end);
			return buffer.GetText(start, end, false) ?? string.Empty;
		}

		void SetBufferText(Gtk.TextBuffer buffer, string text)
		{
			var wasUpdating = _updatingText;
			_updatingText = true;
			try
			{
				buffer.SetText(text, -1);
			}
			finally
			{
				_updatingText = wasUpdating;
			}
		}

		static void UpdateInputHints(IEditorHandler handler, IEditor editor)
		{
			if (handler.PlatformView is not { } platformView)
				return;

			var hints = editor.IsSpellCheckEnabled ? Gtk.InputHints.Spellcheck : Gtk.InputHints.NoSpellcheck;
			if (editor.IsTextPredictionEnabled)
				hints |= Gtk.InputHints.WordCompletion;
			platformView.SetInputHints(hints);
		}
	}
}
