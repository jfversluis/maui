using System;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ButtonHandler : ViewHandler<IButton, Gtk.Button>
	{
		protected override Gtk.Button CreatePlatformView() => Gtk.Button.New();

		protected override void ConnectHandler(Gtk.Button platformView)
		{
			base.ConnectHandler(platformView);
			platformView.OnClicked += OnClicked;
		}

		protected override void DisconnectHandler(Gtk.Button platformView)
		{
			platformView.OnClicked -= OnClicked;
			base.DisconnectHandler(platformView);
		}

		void OnClicked(Gtk.Button sender, EventArgs args)
		{
			// GTK reports a completed click; raise the full press sequence like the other platforms.
			// Clicked can disconnect this handler (e.g. by popping the page), so keep the view.
			if (((IElementHandler)this).VirtualView is not IButton button)
				return;

			button.Pressed();
			button.Clicked();
			button.Released();
		}

		public static void MapStrokeColor(IButtonHandler handler, IButtonStroke buttonStroke) =>
			handler.PlatformView?.UpdateStrokeColor(buttonStroke);

		public static void MapStrokeThickness(IButtonHandler handler, IButtonStroke buttonStroke) =>
			handler.PlatformView?.UpdateStrokeThickness(buttonStroke);

		public static void MapCornerRadius(IButtonHandler handler, IButtonStroke buttonStroke) =>
			handler.PlatformView?.UpdateCornerRadius(buttonStroke);

		public static void MapText(IButtonHandler handler, IText button) =>
			handler.PlatformView?.UpdateText(button);

		public static void MapTextColor(IButtonHandler handler, ITextStyle button) =>
			handler.PlatformView?.UpdateTextColor(button);

		public static void MapCharacterSpacing(IButtonHandler handler, ITextStyle button) =>
			handler.PlatformView?.UpdateCharacterSpacing(button);

		public static void MapFont(IButtonHandler handler, ITextStyle button) =>
			handler.PlatformView?.UpdateFont(button, handler.GetRequiredService<IFontManager>());

		public static void MapPadding(IButtonHandler handler, IButton button) =>
			handler.PlatformView?.UpdatePadding(button.Padding);

		public static void MapImageSource(IButtonHandler handler, IImage image) =>
			MapImageSourceAsync(handler, image).FireAndForget(handler);

		static System.Threading.Tasks.Task MapImageSourceAsync(IButtonHandler handler, IImage image)
		{
			if (image.Source == null)
			{
				handler.PlatformView?.UpdateImage(null);
				return System.Threading.Tasks.Task.CompletedTask;
			}

			return handler.ImageSourceLoader.UpdateImageSourceAsync();
		}

		partial class ButtonImageSourcePartSetter
		{
			public override void SetImageSource(Gdk.Texture? platformImage)
			{
				if (Handler?.PlatformView is not Gtk.Button button)
					return;

				button.UpdateImage(platformImage);
			}
		}
	}
}
