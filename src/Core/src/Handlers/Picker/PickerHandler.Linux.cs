using System;
using System.Linq;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class PickerHandler : ViewHandler<IPicker, Gtk.DropDown>
	{
		Gtk.StringList? _items;
		bool _hasPlaceholder;
		bool _updatingSelection;

		protected override Gtk.DropDown CreatePlatformView()
		{
			_items = Gtk.StringList.New(Array.Empty<string>());
			_hasPlaceholder = false;
			return Gtk.DropDown.New(_items, null);
		}

		protected override void ConnectHandler(Gtk.DropDown platformView)
		{
			base.ConnectHandler(platformView);
			platformView.OnNotify += OnNotify;
		}

		protected override void DisconnectHandler(Gtk.DropDown platformView)
		{
			platformView.OnNotify -= OnNotify;
			base.DisconnectHandler(platformView);
		}

		void OnNotify(GObject.Object sender, GObject.Object.NotifySignalArgs args)
		{
			if (_updatingSelection || args.Pspec.GetName() != "selected" || VirtualView is not { } picker)
				return;

			var selected = PlatformView.GetSelected();
			var index = selected == Gtk.Constants.INVALID_LIST_POSITION || (_hasPlaceholder && selected == 0)
				? -1
				: (int)selected - (_hasPlaceholder ? 1 : 0);
			if (picker.SelectedIndex != index)
				picker.SelectedIndex = index;

			UpdateSelection(picker, refreshPlaceholder: false);
		}

		[Obsolete("Use Microsoft.Maui.Handlers.PickerHandler.MapItems instead")]
		public static void MapReload(IPickerHandler handler, IPicker picker, object? args) =>
			MapItems(handler, picker);

		internal static void MapItems(IPickerHandler handler, IPicker picker)
		{
			if (handler is not PickerHandler { PlatformView: { } dropDown } pickerHandler)
				return;

			var wasUpdating = pickerHandler._updatingSelection;
			pickerHandler._updatingSelection = true;
			try
			{
				pickerHandler._items = Gtk.StringList.New(picker.Items?.ToArray() ?? Array.Empty<string>());
				pickerHandler._hasPlaceholder = false;
				dropDown.SetModel(pickerHandler._items);
				pickerHandler.UpdateSelection(picker, refreshPlaceholder: false);
			}
			finally
			{
				pickerHandler._updatingSelection = wasUpdating;
			}
		}

		public static void MapTitle(IPickerHandler handler, IPicker view)
		{
			if (handler is PickerHandler { _hasPlaceholder: true } pickerHandler)
				pickerHandler.UpdateSelection(view, refreshPlaceholder: true);
		}

		public static void MapTitleColor(IPickerHandler handler, IPicker view)
		{
			// Gtk.DropDown renders the placeholder row with the regular item style.
		}

		public static void MapSelectedIndex(IPickerHandler handler, IPicker view) =>
			(handler as PickerHandler)?.UpdateSelection(view, refreshPlaceholder: false);

		public static void MapCharacterSpacing(IPickerHandler handler, IPicker view) =>
			handler.PlatformView?.UpdateCharacterSpacing(view);

		public static void MapFont(IPickerHandler handler, IPicker view) =>
			handler.PlatformView?.UpdateFont(view, handler.GetRequiredService<IFontManager>());

		public static void MapTextColor(IPickerHandler handler, IPicker view) =>
			handler.PlatformView?.UpdateTextColor(view);

		public static void MapHorizontalTextAlignment(IPickerHandler handler, IPicker view) =>
			handler.PlatformView?.UpdateCss(view.HorizontalTextAlignment switch
			{
				TextAlignment.Center => "text-align: center;",
				TextAlignment.End => "text-align: right;",
				_ => null,
			});

		public static void MapVerticalTextAlignment(IPickerHandler handler, IPicker view) =>
			handler.PlatformView?.SetValign(view.VerticalTextAlignment.ToGtkAlign());

		internal static void MapIsOpen(IPickerHandler handler, IPicker picker)
		{
			// Gtk.DropDown does not expose API to open or close its popover programmatically.
		}

		public static void MapPresentationMode(IPickerHandler handler, IPicker picker)
		{
			// Gtk.DropDown always presents a popover list.
		}

		// GtkDropDown autoselects in a non-empty model, so while SelectedIndex is -1 a
		// placeholder row showing Title is kept at position 0.
		void UpdateSelection(IPicker picker, bool refreshPlaceholder)
		{
			if (PlatformView is not { } dropDown || _items is null)
				return;

			var wasUpdating = _updatingSelection;
			_updatingSelection = true;
			try
			{
				var itemCount = _items.GetNItems() - (_hasPlaceholder ? 1u : 0u);
				var wantsPlaceholder = picker.SelectedIndex < 0 && itemCount > 0;
				if (_hasPlaceholder && (!wantsPlaceholder || refreshPlaceholder))
				{
					_items.Remove(0);
					_hasPlaceholder = false;
				}

				if (wantsPlaceholder && !_hasPlaceholder)
				{
					_items.Splice(0, 0, [picker.Title ?? string.Empty]);
					_hasPlaceholder = true;
				}

				dropDown.SetSelected(
					_hasPlaceholder ? 0
					: picker.SelectedIndex >= 0 ? (uint)picker.SelectedIndex
					: Gtk.Constants.INVALID_LIST_POSITION);
			}
			finally
			{
				_updatingSelection = wasUpdating;
			}
		}
	}
}
