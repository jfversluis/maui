using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class MenuBarHandler : ElementHandler<IMenuBar, Gtk.PopoverMenuBar>, IMenuBarHandler, IMenuModelRoot
	{
		readonly Gio.Menu _model = Gio.Menu.New();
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
				_model.RemoveAll();

				foreach (var item in VirtualView)
				{
					var handler = item.ToHandler(MauiContext);
					MenuModelBuilder.Track(handler, this);

					if (handler.PlatformView is not Gio.Menu submenu)
						continue;

					MenuModelBuilder.Populate(this, submenu, item, actions, MauiContext, item.IsEnabled);
					_model.AppendSubmenu(item.Text ?? string.Empty, submenu);
				}

				PlatformView.InsertActionGroup(MenuModelBuilder.ActionGroupName, actions);
			}
			finally
			{
				_building = false;
			}
		}
	}
}
