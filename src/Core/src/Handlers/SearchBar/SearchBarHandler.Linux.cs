using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class SearchBarHandler : ViewHandler<ISearchBar, Gtk.SearchEntry>
	{
		bool _updatingText;

		public Gtk.SearchEntry? QueryEditor => PlatformView;

		protected override Gtk.SearchEntry CreatePlatformView() => Gtk.SearchEntry.New();

		protected override void ConnectHandler(Gtk.SearchEntry platformView)
		{
			base.ConnectHandler(platformView);
			// 'search-changed' is debounced and gtk_editable_set_text emits 'changed' for the
			// transient empty text. Property notifications are immediate and frozen during
			// set_text, so 'notify::text' reports each change once, with its final text.
			platformView.OnNotify += OnNotify;
			platformView.OnActivate += OnActivate;
		}

		protected override void DisconnectHandler(Gtk.SearchEntry platformView)
		{
			platformView.OnNotify -= OnNotify;
			platformView.OnActivate -= OnActivate;
			base.DisconnectHandler(platformView);
		}

		void OnNotify(GObject.Object sender, GObject.Object.NotifySignalArgs args)
		{
			if (_updatingText || args.Pspec.GetName() != "text" || VirtualView is not { } searchBar || PlatformView is not { } platformView)
				return;

			var text = platformView.GetText();
			if (searchBar.MaxLength >= 0 && text.Length > searchBar.MaxLength)
			{
				text = text[..searchBar.MaxLength];
				SetText(platformView, text);
			}
			searchBar.UpdateText(text);
		}

		void OnActivate(Gtk.SearchEntry sender, System.EventArgs args) =>
			VirtualView?.SearchButtonPressed();

		public static void MapBackground(ISearchBarHandler handler, ISearchBar searchBar) =>
			handler.PlatformView?.UpdateBackground(searchBar);

		public static void MapIsEnabled(ISearchBarHandler handler, ISearchBar searchBar) =>
			handler.PlatformView?.UpdateIsEnabled(searchBar);

		public static void MapText(IViewHandler handler, ISearchBar searchBar)
		{
			if (handler is not SearchBarHandler { PlatformView: { } platformView } searchBarHandler)
				return;

			var text = searchBar.Text ?? string.Empty;
			if (platformView.GetText() != text)
				searchBarHandler.SetText(platformView, text);
		}

		public static void MapPlaceholder(IViewHandler handler, ISearchBar searchBar)
		{
			if (handler.PlatformView is not Gtk.SearchEntry platformView)
				return;
			platformView.SetPlaceholderText(searchBar.Placeholder ?? string.Empty);
			// GTK creates the placeholder label lazily, after any PlaceholderColor was mapped.
			platformView.RefreshDescendantCss();
		}

		public static void MapPlaceholderColor(IViewHandler handler, ISearchBar searchBar) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateSelectorCss("* > text > placeholder",
				searchBar.PlaceholderColor is { } color ? $"color: {color.ToCssColor()};" : null);

		public static void MapFont(IViewHandler handler, ISearchBar searchBar) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateFont(searchBar, handler.GetRequiredService<IFontManager>());

		public static void MapHorizontalTextAlignment(IViewHandler handler, ISearchBar searchBar)
		{
			if (handler.PlatformView is Gtk.Editable editable)
				editable.SetAlignment(searchBar.HorizontalTextAlignment.ToXAlign());
		}

		public static void MapVerticalTextAlignment(IViewHandler handler, ISearchBar searchBar) =>
			(handler.PlatformView as Gtk.Widget)?.SetValign(searchBar.VerticalTextAlignment.ToGtkAlign());

		public static void MapCharacterSpacing(IViewHandler handler, ISearchBar searchBar) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateCharacterSpacing(searchBar);

		public static void MapTextColor(IViewHandler handler, ISearchBar searchBar) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateTextColor(searchBar);

		public static void MapCancelButtonColor(IViewHandler handler, ISearchBar searchBar) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateSelectorCss("* > image:last-child",
				searchBar.CancelButtonColor is { } color ? $"color: {color.ToCssColor()};" : null);

		internal static void MapSearchIconColor(IViewHandler handler, ISearchBar searchBar) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateSelectorCss("* > image:first-child",
				searchBar.SearchIconColor is { } color ? $"color: {color.ToCssColor()};" : null);

		public static void MapIsTextPredictionEnabled(IViewHandler handler, ISearchBar searchBar)
		{
			// Gtk.SearchEntry does not expose input hints.
		}

		public static void MapIsSpellCheckEnabled(IViewHandler handler, ISearchBar searchBar)
		{
			// Gtk.SearchEntry does not expose input hints.
		}

		public static void MapMaxLength(IViewHandler handler, ISearchBar searchBar)
		{
			if (searchBar.MaxLength >= 0 && (searchBar.Text?.Length ?? 0) > searchBar.MaxLength)
				searchBar.UpdateText(searchBar.Text![..searchBar.MaxLength]);
		}

		public static void MapIsReadOnly(IViewHandler handler, ISearchBar searchBar)
		{
			if (handler.PlatformView is Gtk.Editable editable)
				editable.SetEditable(!searchBar.IsReadOnly);
		}

		public static void MapKeyboard(IViewHandler handler, ISearchBar searchBar)
		{
			// Gtk.SearchEntry does not expose an input purpose.
		}

		public static void MapReturnType(IViewHandler handler, ISearchBar searchBar)
		{
			// Desktop GTK search entries have no soft-keyboard return key to configure.
		}

		public static void MapCursorPosition(ISearchBarHandler handler, ISearchBar searchBar) =>
			handler.PlatformView?.SetPosition(System.Math.Clamp(searchBar.CursorPosition, 0, searchBar.Text?.Length ?? 0));

		public static void MapSelectionLength(ISearchBarHandler handler, ISearchBar searchBar)
		{
			if (handler.PlatformView is not { } platformView || searchBar.SelectionLength <= 0)
				return;

			var length = searchBar.Text?.Length ?? 0;
			var start = System.Math.Clamp(searchBar.CursorPosition, 0, length);
			platformView.SelectRegion(start, System.Math.Clamp(start + searchBar.SelectionLength, 0, length));
		}

		void SetText(Gtk.SearchEntry platformView, string text)
		{
			var wasUpdating = _updatingText;
			_updatingText = true;
			try
			{
				platformView.SetText(text);
			}
			finally
			{
				_updatingText = wasUpdating;
			}
		}
	}
}
