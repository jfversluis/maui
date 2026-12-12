using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ToolbarHandler : ElementHandler<IToolbar, Gtk.HeaderBar>
	{
		Gtk.Label? _titleLabel;

		protected override Gtk.HeaderBar CreatePlatformElement()
		{
			// The window keeps its own decorated title bar, so this bar only shows navigation chrome.
			var headerBar = Gtk.HeaderBar.New();
			headerBar.SetShowTitleButtons(false);
			headerBar.AddCssClass("maui-toolbar");

			_titleLabel = Gtk.Label.New(null);
			_titleLabel.AddCssClass("title");
			_titleLabel.SetEllipsize(Pango.EllipsizeMode.End);
			headerBar.SetTitleWidget(_titleLabel);

			return headerBar;
		}

		public static void MapTitle(IToolbarHandler arg1, IToolbar arg2)
		{
			if (arg1 is ToolbarHandler { _titleLabel: { } label })
				label.SetText(arg2.Title ?? string.Empty);
		}

		private protected override void OnDisconnectHandler(object platformView)
		{
			base.OnDisconnectHandler(platformView);

			if (platformView is Gtk.HeaderBar headerBar
				&& MauiContext?.GetOptionalPlatformWindow()?.GetRootContainer() is WindowRootViewContainer root
				&& root.Toolbar == headerBar)
			{
				root.SetToolbar(null);
			}
		}
	}
}
