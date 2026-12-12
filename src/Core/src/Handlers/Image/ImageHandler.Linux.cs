using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ImageHandler : ViewHandler<IImage, Gtk.Picture>
	{
		protected override Gtk.Picture CreatePlatformView()
		{
			var picture = Gtk.Picture.New();
			picture.SetCanShrink(true);
			return picture;
		}

		protected override void DisconnectHandler(Gtk.Picture platformView)
		{
			base.DisconnectHandler(platformView);
			SourceLoader.Reset();
		}

		public static void MapAspect(IImageHandler handler, IImage image) =>
			handler.PlatformView?.UpdateAspect(image);

		public static void MapIsAnimationPlaying(IImageHandler handler, IImage image)
		{
			// Gdk.Texture images are static; animated images are not supported on Linux.
		}

		public static void MapSource(IImageHandler handler, IImage image) =>
			MapSourceAsync(handler, image).FireAndForget(handler);

		public static System.Threading.Tasks.Task MapSourceAsync(IImageHandler handler, IImage image) =>
			handler.SourceLoader.UpdateImageSourceAsync();

		partial class ImageImageSourcePartSetter
		{
			public override void SetImageSource(Gdk.Texture? platformImage)
			{
				if (Handler?.PlatformView is not Gtk.Picture picture)
					return;

				picture.SetPaintable(platformImage);
				Handler.VirtualView.InvalidateMeasure();
			}
		}
	}
}
