using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class MenuBarItemHandler : ElementHandler<IMenuBarItem, Gio.Menu>, IMenuBarItemHandler
	{
		protected override Gio.Menu CreatePlatformElement() => Gio.Menu.New();

		public static void MapText(IMenuBarItemHandler handler, IMenuBarItem view) =>
			MenuModelBuilder.Invalidate(handler);

		public static void MapIsEnabled(IMenuBarItemHandler handler, IMenuBarItem view) =>
			MenuModelBuilder.Invalidate(handler);

		public void Add(IMenuElement view) => MenuModelBuilder.Invalidate(this);

		public void Remove(IMenuElement view) => MenuModelBuilder.Invalidate(this);

		public void Clear() => MenuModelBuilder.Invalidate(this);

		public void Insert(int index, IMenuElement view) => MenuModelBuilder.Invalidate(this);
	}
}
