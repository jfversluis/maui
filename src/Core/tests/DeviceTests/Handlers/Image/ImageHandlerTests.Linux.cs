using System;

namespace Microsoft.Maui.DeviceTests
{
	public partial class ImageHandlerTests<TImageHandler, TStub>
	{
		Gtk.Picture GetPlatformImageView(IImageHandler imageHandler) =>
			imageHandler.PlatformView;

		// Gtk.Picture has no notion of a playing animation; the Linux handler maps
		// IsAnimationPlaying to nothing, so nothing can ever be reported as playing.
		bool GetNativeIsAnimationPlaying(IImageHandler imageHandler) =>
			false;

		Aspect GetNativeAspect(IImageHandler imageHandler) =>
			GetPlatformImageView(imageHandler).GetContentFit() switch
			{
				Gtk.ContentFit.Contain => Aspect.AspectFit,
				Gtk.ContentFit.Cover => Aspect.AspectFill,
				Gtk.ContentFit.Fill => Aspect.Fill,
				Gtk.ContentFit.ScaleDown => Aspect.Center,
				_ => throw new ArgumentOutOfRangeException("ContentFit")
			};
	}
}
