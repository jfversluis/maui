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
		float _xalign;

		protected override Gtk.DropDown CreatePlatformView()
		{
			_items = Gtk.StringList.New(Array.Empty<string>());
			_hasPlaceholder = false;
			var dropDown = Gtk.DropDown.New(_items, null);

			// Keep GTK's default factory (with its selection checkmark) for the popup list and
			// use an alignable label for the selected item shown in the button.
			dropDown.SetListFactory(dropDown.GetFactory());
			dropDown.SetFactory(CreateButtonFactory());
			return dropDown;
		}

		Gtk.SignalListItemFactory CreateButtonFactory()
		{
			var factory = Gtk.SignalListItemFactory.New();
			factory.OnSetup += OnButtonItemSetup;
			factory.OnBind += OnButtonItemBind;
			return factory;
		}

		void OnButtonItemSetup(Gtk.SignalListItemFactory sender, Gtk.SignalListItemFactory.SetupSignalArgs args)
		{
			var label = Gtk.Label.New(null);
			label.SetXalign(_xalign);
			label.SetEllipsize(Pango.EllipsizeMode.End);
			// The theme colours the dropdown button, so the label needs the text colour itself.
			if (((IElementHandler)this).VirtualView is IPicker picker)
				label.UpdateTextColor(picker);
			((Gtk.ListItem)args.Object).SetChild(label);
		}

		static void OnButtonItemBind(Gtk.SignalListItemFactory sender, Gtk.SignalListItemFactory.BindSignalArgs args)
		{
			var listItem = (Gtk.ListItem)args.Object;
			if (listItem.GetChild() is Gtk.Label label)
				label.SetText((listItem.GetItem() as Gtk.StringObject)?.GetString() ?? string.Empty);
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

		public static void MapTextColor(IPickerHandler handler, IPicker view)
		{
			if (handler is PickerHandler { PlatformView: { } dropDown } pickerHandler)
				dropDown.SetFactory(pickerHandler.CreateButtonFactory());
		}

		public static void MapHorizontalTextAlignment(IPickerHandler handler, IPicker view)
		{
			if (handler is not PickerHandler { PlatformView: { } dropDown } pickerHandler)
				return;

			var xalign = view.HorizontalTextAlignment switch
			{
				TextAlignment.Center => 0.5f,
				TextAlignment.End => 1f,
				_ => 0f,
			};
			if (pickerHandler._xalign == xalign)
				return;

			// The button's label is created by the factory, so replace it to apply the alignment.
			pickerHandler._xalign = xalign;
			dropDown.SetFactory(pickerHandler.CreateButtonFactory());
		}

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
