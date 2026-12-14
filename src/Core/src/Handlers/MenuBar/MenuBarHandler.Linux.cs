using System.Collections.Generic;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class MenuBarHandler : ElementHandler<IMenuBar, Gtk.PopoverMenuBar>, IMenuBarHandler, IMenuModelRoot
	{
		readonly Gio.Menu _model = Gio.Menu.New();
		Gtk.ShortcutController? _shortcuts;
		bool _building;

		protected override Gtk.PopoverMenuBar CreatePlatformElement() =>
			Gtk.PopoverMenuBar.NewFromModel(_model);

		public override void SetVirtualView(IElement view)
		{
			base.SetVirtualView(view);
			Rebuild();
		}

		public void Add(IMenuBarItem view) => Rebuild();

		public void Remove(IMenuBarItem view) => Rebuild();

		public void Clear() => Rebuild();

		public void Insert(int index, IMenuBarItem view) => Rebuild();

		void IMenuModelRoot.InvalidateMenuModel() => Rebuild();

		void Rebuild()
		{
			if (_building || VirtualView is null || MauiContext is null || PlatformView is null)
				return;

			_building = true;
			try
			{
				var actions = Gio.SimpleActionGroup.New();
				var shortcuts = new List<(string Accelerator, string ActionName)>();
				_model.RemoveAll();

				foreach (var item in VirtualView)
				{
					var handler = item.ToHandler(MauiContext);
					MenuModelBuilder.Track(handler, this);

					if (handler.PlatformView is not Gio.Menu submenu)
						continue;

					MenuModelBuilder.Populate(this, submenu, item, actions, MauiContext, item.IsEnabled, shortcuts);
					_model.AppendSubmenu(item.Text ?? string.Empty, submenu);
				}

				PlatformView.InsertActionGroup(MenuModelBuilder.ActionGroupName, actions);
				UpdateShortcuts(shortcuts);
			}
			finally
			{
				_building = false;
			}
		}

		// GtkPopoverMenuBar only displays the "accel" attribute; a global-scope shortcut controller
		// on the menu bar makes the accelerators active while its window has focus.
		void UpdateShortcuts(List<(string Accelerator, string ActionName)> shortcuts)
		{
			if (_shortcuts is not null)
			{
				PlatformView.RemoveController(_shortcuts);
				_shortcuts = null;
			}

			if (shortcuts.Count == 0)
				return;

			var controller = Gtk.ShortcutController.New();
			controller.SetScope(Gtk.ShortcutScope.Global);

			foreach (var (accelerator, actionName) in shortcuts)
			{
				if (Gtk.ShortcutTrigger.ParseString(accelerator) is { } trigger)
					controller.AddShortcut(Gtk.Shortcut.New(trigger, Gtk.NamedAction.New(actionName)));
			}

			PlatformView.AddController(controller);
			_shortcuts = controller;
		}
	}
}
