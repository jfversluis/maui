using System;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ImageButtonHandler : ViewHandler<IImageButton, Gtk.Button>
	{
		protected override Gtk.Button CreatePlatformView()
		{
			var picture = Gtk.Picture.New();
			picture.SetCanShrink(true);
			var button = Gtk.Button.New();
			button.SetChild(picture);
			return button;
		}

		protected override void ConnectHandler(Gtk.Button platformView)
		{
			base.ConnectHandler(platformView);
			platformView.OnClicked += OnClicked;
		}

		protected override void DisconnectHandler(Gtk.Button platformView)
		{
			platformView.OnClicked -= OnClicked;
			base.DisconnectHandler(platformView);
			SourceLoader.Reset();
		}

		void OnClicked(Gtk.Button sender, EventArgs args)
		{
			if (VirtualView is not { } imageButton)
				return;

			imageButton.Pressed();
			imageButton.Clicked();
			imageButton.Released();
		}

		public static void MapStrokeColor(IImageButtonHandler handler, IButtonStroke buttonStroke) =>
			handler.PlatformView?.UpdateStrokeColor(buttonStroke);

		public static void MapStrokeThickness(IImageButtonHandler handler, IButtonStroke buttonStroke) =>
			handler.PlatformView?.UpdateStrokeThickness(buttonStroke);

		public static void MapCornerRadius(IImageButtonHandler handler, IButtonStroke buttonStroke) =>
			handler.PlatformView?.UpdateCornerRadius(buttonStroke);

		public static void MapPadding(IImageButtonHandler handler, IImageButton imageButton) =>
			handler.PlatformView?.UpdatePadding(imageButton.Padding);

		partial class ImageButtonImageSourcePartSetter
		{
			public override void SetImageSource(Gdk.Texture? platformImage)
			{
				if (Handler?.PlatformView?.GetChild() is not Gtk.Picture picture)
					return;

				picture.SetPaintable(platformImage);
				Handler.VirtualView.InvalidateMeasure();
			}
		}
	}
}
