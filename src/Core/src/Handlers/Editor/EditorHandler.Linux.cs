using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class EditorHandler : ViewHandler<IEditor, Gtk.TextView>
	{
		Gtk.EventControllerFocus? _focusController;
		Gtk.EventControllerScroll? _scrollController;
		bool _updatingText;
		bool _pendingClear;
		Gtk.Label? _placeholder;

		protected override Gtk.TextView CreatePlatformView()
		{
			var textView = Gtk.TextView.New();
			textView.SetWrapMode(Gtk.WrapMode.WordChar);
			textView.SetAcceptsTab(false);
			// Keep text that outgrows the measured size inside the editor, as other platforms do.
			textView.SetOverflow(Gtk.Overflow.Hidden);
			return textView;
		}

		protected override void ConnectHandler(Gtk.TextView platformView)
		{
			base.ConnectHandler(platformView);
			platformView.GetBuffer().OnChanged += OnBufferChanged;
			_focusController = Gtk.EventControllerFocus.New();
			_focusController.OnLeave += OnFocusLeave;
			platformView.AddController(_focusController);
			// The text view is arranged at the editor's height and scrolls its own content, which GTK
			// otherwise only does for the caret; scroll it with the wheel as other platforms do.
			_scrollController = Gtk.EventControllerScroll.New(Gtk.EventControllerScrollFlags.Vertical);
			_scrollController.OnScroll += OnScroll;
			platformView.AddController(_scrollController);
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
			if (_scrollController is not null)
			{
				_scrollController.OnScroll -= OnScroll;
				platformView.RemoveController(_scrollController);
				_scrollController = null;
			}
			base.DisconnectHandler(platformView);
		}

		bool OnScroll(Gtk.EventControllerScroll sender, Gtk.EventControllerScroll.ScrollSignalArgs args)
		{
			if (PlatformView?.GetVadjustment() is not { } adjustment)
				return false;

			var max = adjustment.GetUpper() - adjustment.GetPageSize();
			if (max <= 0)
				return false;

			// GtkScrolledWindow scrolls by page_size^(2/3) per wheel step.
			var step = sender.GetUnit() == Gdk.ScrollUnit.Wheel ? Math.Pow(adjustment.GetPageSize(), 2.0 / 3.0) : 1;
			var value = Math.Clamp(adjustment.GetValue() + args.Dy * step, 0, max);
			if (value == adjustment.GetValue())
				return false;

			adjustment.SetValue(value);
			return true;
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

		// Gtk.TextView reports the size of its text laid out at its last allocated width rather
		// than for the requested width, so before the first allocation wrapped text measures one
		// character wide and very tall. Lay out the text with Pango at the resolved width instead.
		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			if (PlatformView is not { } platformView || VirtualView is not { } editor)
				return base.GetDesiredSize(widthConstraint, heightConstraint);

			var text = GetText(platformView.GetBuffer());
			if (text.Length == 0)
				text = editor.Placeholder ?? string.Empty;

			int chromeWidth = platformView.GetLeftMargin() + platformView.GetRightMargin();
			int chromeHeight = platformView.GetTopMargin() + platformView.GetBottomMargin();

			using var layout = platformView.CreatePangoLayout(text.Length == 0 ? " " : text);
			layout.GetPixelSize(out var textWidth, out _);

			// Leave room for the cursor after the last character.
			double width = ResolveLength(textWidth + chromeWidth + 1, editor.Width, editor.MinimumWidth, editor.MaximumWidth, widthConstraint);

			layout.SetWidth((int)Math.Max(1, width - chromeWidth) * Pango.Constants.SCALE);
			layout.SetWrap(Pango.WrapMode.WordChar);
			layout.GetPixelSize(out _, out var textHeight);
			double height = ResolveLength(textHeight + chromeHeight, editor.Height, editor.MinimumHeight, editor.MaximumHeight, heightConstraint);

			return new Size(width, height);
		}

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
		// Overlay children are allocated their minimum size, so the label must not wrap.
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
