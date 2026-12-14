using System.Collections.Generic;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class MenuFlyoutHandler : ElementHandler<IMenuFlyout, Gtk.PopoverMenu>, IMenuFlyoutHandler, IMenuModelRoot
	{
		readonly Gio.Menu _model = Gio.Menu.New();
		bool _building;

		/// <summary>
		/// The accelerators of the flyout's items. The context flyout owner attaches this controller so the
		/// accelerators work while the menu is closed, like on other platforms.
		/// </summary>
		internal Gtk.ShortcutController Shortcuts { get; } = MenuModelBuilder.CreateShortcutController();

		protected override Gtk.PopoverMenu CreatePlatformElement()
		{
			var popover = Gtk.PopoverMenu.NewFromModel(_model);
			popover.SetHasArrow(false);
			return popover;
		}

		public override void SetVirtualView(IElement view)
		{
			base.SetVirtualView(view);
			Rebuild();
		}

		public void Add(IMenuElement view) => Rebuild();

		public void Remove(IMenuElement view) => Rebuild();

		public void Clear() => Rebuild();

		public void Insert(int index, IMenuElement view) => Rebuild();

		void IMenuModelRoot.InvalidateMenuModel() => Rebuild();

		void Rebuild()
		{
			if (_building || VirtualView is null || MauiContext is null || PlatformView is null)
				return;

			_building = true;
			try
			{
				var actions = Gio.SimpleActionGroup.New();
				var shortcuts = new List<(string Accelerator, Gio.SimpleAction Action)>();
				MenuModelBuilder.Populate(this, _model, VirtualView, actions, MauiContext, true, shortcuts);
				PlatformView.InsertActionGroup(MenuModelBuilder.ActionGroupName, actions);
				MenuModelBuilder.UpdateShortcuts(Shortcuts, shortcuts);
			}
			finally
			{
				_building = false;
			}
		}
	}
}
