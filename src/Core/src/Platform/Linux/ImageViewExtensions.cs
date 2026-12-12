namespace Microsoft.Maui.Platform;

internal static class ImageViewExtensions
{
	internal static void UpdateAspect(this Gtk.Picture picture, IImage image) =>
		picture.SetContentFit(image.Aspect switch
		{
			Aspect.AspectFill => Gtk.ContentFit.Cover,
			Aspect.Fill => Gtk.ContentFit.Fill,
			Aspect.Center => Gtk.ContentFit.ScaleDown,
			_ => Gtk.ContentFit.Contain,
		});
}
