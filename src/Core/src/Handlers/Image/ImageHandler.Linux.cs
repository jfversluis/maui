using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ImageHandler : ViewHandler<IImage, Gtk.Picture>
	{
		Gdk.Texture? _sourceTexture;
		PictureAnimator? _animator;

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
			StopAnimation();
			_sourceTexture = null;
		}

		public static void MapAspect(IImageHandler handler, IImage image) =>
			handler.PlatformView?.UpdateAspect(image);

		public static void MapIsAnimationPlaying(IImageHandler handler, IImage image) =>
			(handler as ImageHandler)?.UpdateAnimation();

		public static void MapSource(IImageHandler handler, IImage image) =>
			MapSourceAsync(handler, image).FireAndForget(handler);

		public static System.Threading.Tasks.Task MapSourceAsync(IImageHandler handler, IImage image) =>
			handler.SourceLoader.UpdateImageSourceAsync();

		void SetSourceTexture(Gtk.Picture picture, Gdk.Texture? texture)
		{
			StopAnimation();
			_sourceTexture = texture;
			picture.SetPaintable(texture);
			UpdateAnimation();
		}

		void UpdateAnimation()
		{
			if (_animator is null)
			{
				if (_sourceTexture is null || PlatformView is not Gtk.Picture picture ||
					TextureLoader.GetAnimation(_sourceTexture) is not GdkPixbuf.PixbufAnimation animation)
					return;

				_animator = new PictureAnimator(picture, animation);
			}

			if (VirtualView?.IsAnimationPlaying == true)
				_animator.Start();
			else
				_animator.Stop();
		}

		void StopAnimation()
		{
			_animator?.Dispose();
			_animator = null;
		}

		partial class ImageImageSourcePartSetter
		{
			public override void SetImageSource(Gdk.Texture? platformImage)
			{
				if (Handler?.PlatformView is not Gtk.Picture picture)
					return;

				if (Handler is ImageHandler imageHandler)
					imageHandler.SetSourceTexture(picture, platformImage);
				else
					picture.SetPaintable(platformImage);

				Handler.VirtualView.InvalidateMeasure();
			}
		}
	}
}
