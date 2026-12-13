using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class EntryHandler : ViewHandler<IEntry, Gtk.Entry>
	{
		bool _updatingText;

		protected override Gtk.Entry CreatePlatformView() => Gtk.Entry.New();

		protected override void ConnectHandler(Gtk.Entry platformView)
		{
			base.ConnectHandler(platformView);
			// gtk_editable_set_text deletes and then inserts, emitting 'changed' twice, but
			// freezes property notifications, so 'notify::text' reports only the final text.
			platformView.OnNotify += OnNotify;
			platformView.OnActivate += OnActivate;
			platformView.OnIconPress += OnIconPress;
		}

		protected override void DisconnectHandler(Gtk.Entry platformView)
		{
			platformView.OnNotify -= OnNotify;
			platformView.OnActivate -= OnActivate;
			platformView.OnIconPress -= OnIconPress;
			base.DisconnectHandler(platformView);
		}

		void OnNotify(GObject.Object sender, GObject.Object.NotifySignalArgs args)
		{
			if (_updatingText || args.Pspec.GetName() != "text" || VirtualView is not { } entry || PlatformView is not { } platformView)
				return;

			OnTextChanged(platformView, entry);
		}

		void OnTextChanged(Gtk.Entry sender, IEntry entry)
		{
			// GTK treats a max length of 0 as unlimited, while MAUI allows no text.
			if (entry.MaxLength == 0 && sender.GetText().Length > 0)
			{
				MapText(this, entry);
				return;
			}

			entry.UpdateText(sender.GetText());
		}

		void OnActivate(Gtk.Entry sender, System.EventArgs args) =>
			VirtualView?.Completed();

		void OnIconPress(Gtk.Entry sender, Gtk.Entry.IconPressSignalArgs args)
		{
			if (args.IconPos == Gtk.EntryIconPosition.Secondary)
				sender.SetText(string.Empty);
		}

		public static void MapText(IEntryHandler handler, IEntry entry)
		{
			if (handler is not EntryHandler { PlatformView: { } platformView } entryHandler)
				return;

			var text = entry.Text.TrimToMaxLength(entry.MaxLength) ?? string.Empty;

			// The text is clipped to the max length, which is reported back like typed text is.
			if (entry.Text is { } current && current != text)
				entry.UpdateText(text);

			if (platformView.GetText() == text)
				return;

			var wasUpdating = entryHandler._updatingText;
			entryHandler._updatingText = true;
			try
			{
				platformView.SetText(text);
			}
			finally
			{
				entryHandler._updatingText = wasUpdating;
			}

			MapClearButtonVisibility(handler, entry);
		}

		public static void MapTextColor(IEntryHandler handler, IEntry entry) =>
			handler.PlatformView?.UpdateTextColor(entry);

		public static void MapIsPassword(IEntryHandler handler, IEntry entry) =>
			handler.PlatformView?.SetVisibility(!entry.IsPassword);

		public static void MapHorizontalTextAlignment(IEntryHandler handler, IEntry entry) =>
			handler.PlatformView?.SetAlignment(entry.HorizontalTextAlignment.ToXAlign());

		public static void MapVerticalTextAlignment(IEntryHandler handler, IEntry entry) =>
			handler.PlatformView?.SetValign(entry.VerticalTextAlignment.ToGtkAlign());

		public static void MapIsTextPredictionEnabled(IEntryHandler handler, IEntry entry) =>
			UpdateInputHints(handler, entry);

		public static void MapIsSpellCheckEnabled(IEntryHandler handler, IEntry entry) =>
			UpdateInputHints(handler, entry);

		public static void MapMaxLength(IEntryHandler handler, IEntry entry)
		{
			handler.PlatformView?.SetMaxLength(entry.MaxLength < 0 ? 0 : entry.MaxLength);
			MapText(handler, entry);
		}

		public static void MapPlaceholder(IEntryHandler handler, IEntry entry)
		{
			if (handler.PlatformView is not { } platformView)
				return;
			platformView.SetPlaceholderText(entry.Placeholder ?? string.Empty);
			// GTK creates the placeholder label lazily, after any PlaceholderColor was mapped.
			platformView.RefreshDescendantCss();
		}

		public static void MapPlaceholderColor(IEntryHandler handler, IEntry entry) =>
			handler.PlatformView?.UpdateSelectorCss("* > text > placeholder",
				entry.PlaceholderColor is { } color ? $"color: {color.ToCssColor()};" : null);

		public static void MapIsReadOnly(IEntryHandler handler, IEntry entry) =>
			handler.PlatformView?.SetEditable(!entry.IsReadOnly);

		public static void MapKeyboard(IEntryHandler handler, IEntry entry) =>
			handler.PlatformView?.SetInputPurpose(entry.Keyboard.ToInputPurpose());

		public static void MapFont(IEntryHandler handler, IEntry entry) =>
			handler.PlatformView?.UpdateFont(entry, handler.GetRequiredService<IFontManager>());

		public static void MapReturnType(IEntryHandler handler, IEntry entry)
		{
			// Desktop GTK entries have no soft-keyboard return key to configure.
		}

		public static void MapClearButtonVisibility(IEntryHandler handler, IEntry entry)
		{
			if (handler.PlatformView is not { } platformView)
				return;

			var show = entry.ClearButtonVisibility == ClearButtonVisibility.WhileEditing
				&& !entry.IsReadOnly
				&& !string.IsNullOrEmpty(entry.Text);
			platformView.SetIconFromIconName(Gtk.EntryIconPosition.Secondary, show ? "edit-clear-symbolic" : null);
		}

		public static void MapCharacterSpacing(IEntryHandler handler, IEntry entry) =>
			handler.PlatformView?.UpdateCharacterSpacing(entry);

		public static void MapCursorPosition(IEntryHandler handler, IEntry entry)
		{
			if (handler.PlatformView is not { } platformView)
				return;

			platformView.SetPosition(System.Math.Clamp(entry.CursorPosition, 0, entry.Text?.Length ?? 0));
		}

		public static void MapSelectionLength(IEntryHandler handler, IEntry entry)
		{
			if (handler.PlatformView is not { } platformView || entry.SelectionLength <= 0)
				return;

			var length = entry.Text?.Length ?? 0;
			var start = System.Math.Clamp(entry.CursorPosition, 0, length);
			platformView.SelectRegion(start, System.Math.Clamp(start + entry.SelectionLength, 0, length));
		}

		static void UpdateInputHints(IEntryHandler handler, IEntry entry)
		{
			if (handler.PlatformView is not { } platformView)
				return;

			var hints = Gtk.InputHints.None;
			if (entry.IsSpellCheckEnabled)
				hints |= Gtk.InputHints.Spellcheck;
			else
				hints |= Gtk.InputHints.NoSpellcheck;
			if (entry.IsTextPredictionEnabled)
				hints |= Gtk.InputHints.WordCompletion;
			platformView.SetInputHints(hints);
		}
	}
}
