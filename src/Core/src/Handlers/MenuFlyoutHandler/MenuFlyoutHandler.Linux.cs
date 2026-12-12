using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class MenuFlyoutHandler : ElementHandler<IMenuFlyout, Gtk.PopoverMenu>, IMenuFlyoutHandler, IMenuModelRoot
	{
		readonly Gio.Menu _model = Gio.Menu.New();
		bool _building;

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
				MenuModelBuilder.Populate(this, _model, VirtualView, actions, MauiContext, true);
				PlatformView.InsertActionGroup(MenuModelBuilder.ActionGroupName, actions);
			}
			finally
			{
				_building = false;
			}
		}
	}
}
