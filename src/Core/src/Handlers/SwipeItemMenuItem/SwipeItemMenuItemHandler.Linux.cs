using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class SwipeItemMenuItemHandler : ElementHandler<ISwipeItemMenuItem, Gtk.Widget>
	{
		protected override Gtk.Widget CreatePlatformElement()
		{
			var button = Gtk.Button.New();
			button.AddCssClass("maui-swipe-item");
			button.SetVexpand(true);
			button.SetHexpand(true);
			return button;
		}

		protected override void ConnectHandler(Gtk.Widget platformView)
		{
			base.ConnectHandler(platformView);

			if (platformView is Gtk.Button button)
				button.OnClicked += OnClicked;
		}

		protected override void DisconnectHandler(Gtk.Widget platformView)
		{
			if (platformView is Gtk.Button button)
				button.OnClicked -= OnClicked;

			base.DisconnectHandler(platformView);
		}

		void OnClicked(Gtk.Button sender, EventArgs args)
		{
			if (VirtualView is { IsEnabled: true } item)
				item.OnInvoked();
		}

		public static void MapTextColor(ISwipeItemMenuItemHandler handler, ITextStyle view)
		{
			handler.PlatformView.UpdateTextColor(view);

			if (view is ISwipeItemMenuItem menuItem)
				UpdateTextColorIconDependency(handler, menuItem);
		}

		public static void MapCharacterSpacing(ISwipeItemMenuItemHandler handler, ITextStyle view) =>
			handler.PlatformView.UpdateCharacterSpacing(view);

		public static void MapFont(ISwipeItemMenuItemHandler handler, ITextStyle view)
		{
			if (handler.MauiContext?.Services.GetService(typeof(IFontManager)) is IFontManager fontManager)
				handler.PlatformView.UpdateFont(view, fontManager);
		}

		public static void MapText(ISwipeItemMenuItemHandler handler, ISwipeItemMenuItem view)
		{
			if (handler.PlatformView is Gtk.Button button)
				button.UpdateText(view.Text);

			handler.PlatformView.SetTooltipText(view.Text);
		}

		public static void MapBackground(ISwipeItemMenuItemHandler handler, ISwipeItemMenuItem view)
		{
			var color = view.Background.ToColor();
			handler.PlatformView.UpdateCss(color is null
				? null
				: $"background-image: none; background-color: {color.ToCssColor()}; border-radius: 0; border: none; box-shadow: none;");

			UpdateBackgroundColorDependencies(handler);
		}

		public static void MapVisibility(ISwipeItemMenuItemHandler handler, ISwipeItemMenuItem view)
		{
			handler.PlatformView.SetVisible(view.Visibility == Visibility.Visible);
			SwipeViewHandler.InvalidateSwipeItems(view);
		}

		static partial void UpdateIconColorPlatform(
			ISwipeItemMenuItemHandler handler,
			ISwipeItemMenuItem view,
			ref bool handled)
		{
		}

		partial class SwipeItemMenuItemImageSourcePartSetter
		{
			public override void SetImageSource(Gdk.Texture? platformImage)
			{
				if (Handler?.PlatformView is Gtk.Button button)
					button.UpdateImage(platformImage);
			}
		}
	}
}
