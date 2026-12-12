namespace Microsoft.Maui.Handlers
{
	public partial class MenuFlyoutSeparatorHandler
	{
		// GIO menu models express separators as section boundaries; the root menu handler
		// starts a new section when it encounters a separator, so this model stays empty.
		protected override Gio.Menu CreatePlatformElement() => Gio.Menu.New();
	}
}
