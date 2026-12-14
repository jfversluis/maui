using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class MenuFlyoutItemHandler
	{
		protected override Gio.SimpleAction CreatePlatformElement() =>
			Gio.SimpleAction.New(MenuModelBuilder.CreateActionName(), null);

		protected override void ConnectHandler(Gio.SimpleAction platformView)
		{
			base.ConnectHandler(platformView);
			platformView.OnActivate += OnActivate;
		}

		protected override void DisconnectHandler(Gio.SimpleAction platformView)
		{
			platformView.OnActivate -= OnActivate;
			base.DisconnectHandler(platformView);
		}

		void OnActivate(Gio.SimpleAction sender, Gio.SimpleAction.ActivateSignalArgs args) =>
			VirtualView?.Clicked();

		public static void MapText(IMenuFlyoutItemHandler handler, IMenuFlyoutItem view) =>
			MenuModelBuilder.Invalidate(handler);

		public static void MapKeyboardAccelerators(IMenuFlyoutItemHandler handler, IMenuFlyoutItem view) =>
			MenuModelBuilder.Invalidate(handler);

		public static void MapIsEnabled(IMenuFlyoutItemHandler handler, IMenuFlyoutItem view) =>
			MenuModelBuilder.Invalidate(handler);
	}
}
