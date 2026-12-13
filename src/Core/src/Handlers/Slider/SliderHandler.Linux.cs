using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class SliderHandler : ViewHandler<ISlider, Gtk.Scale>
	{
		protected override Gtk.Scale CreatePlatformView()
		{
			var scale = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, 0, 1, 0.01);
			scale.SetDrawValue(false);
			return scale;
		}

		protected override void ConnectHandler(Gtk.Scale platformView)
		{
			base.ConnectHandler(platformView);
			platformView.OnValueChanged += OnValueChanged;
		}

		protected override void DisconnectHandler(Gtk.Scale platformView)
		{
			platformView.OnValueChanged -= OnValueChanged;
			base.DisconnectHandler(platformView);
		}

		void OnValueChanged(Gtk.Range sender, System.EventArgs args)
		{
			if (VirtualView is { } slider && slider.Value != sender.GetValue())
				slider.Value = sender.GetValue();
		}

		public static void MapMinimum(IViewHandler handler, ISlider slider) =>
			UpdateRange(handler, slider);

		public static void MapMaximum(IViewHandler handler, ISlider slider) =>
			UpdateRange(handler, slider);

		public static void MapValue(IViewHandler handler, ISlider slider)
		{
			if (handler.PlatformView is Gtk.Scale scale && scale.GetValue() != slider.Value)
				scale.SetValue(slider.Value);
		}

		public static void MapMinimumTrackColor(IViewHandler handler, ISlider slider) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateSelectorCss("* > trough > highlight",
				slider.MinimumTrackColor is { } color ? $"background-color: {color.ToCssColor()}; background-image: none; border-color: {color.ToCssColor()};" : null);

		public static void MapMaximumTrackColor(IViewHandler handler, ISlider slider) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateSelectorCss("* > trough",
				slider.MaximumTrackColor is { } color ? $"background-color: {color.ToCssColor()}; background-image: none; border-color: {color.ToCssColor()};" : null);

		public static void MapThumbColor(IViewHandler handler, ISlider slider) =>
			(handler.PlatformView as Gtk.Widget)?.UpdateSelectorCss("* > trough > slider",
				slider.ThumbColor is { } color ? $"background-color: {color.ToCssColor()}; background-image: none;" : null);

		public static void MapThumbImageSource(IViewHandler handler, ISlider slider) =>
			MapThumbImageSourceAsync(handler, slider).FireAndForget(handler);

		internal static async Task MapThumbImageSourceAsync(IViewHandler handler, ISlider slider)
		{
			if (handler.PlatformView is not Gtk.Scale scale)
				return;

			var source = slider.ThumbImageSource;
			if (source is null || handler.MauiContext is not { } mauiContext)
			{
				UpdateThumbImage(scale, null);
				return;
			}

			var provider = mauiContext.Services.GetRequiredService<IImageSourceServiceProvider>();
			using var result = await provider.GetRequiredImageSourceService(source).GetTextureAsync(source);

			// Another update replaced the source while this one was loading.
			if (!ReferenceEquals(source, slider.ThumbImageSource))
				return;

			UpdateThumbImage(scale, result?.Value);
			// The thumb size changes the scale's height after the initial layout.
			slider.InvalidateMeasure();
		}

		static void UpdateThumbImage(Gtk.Scale scale, Gdk.Texture? texture)
		{
			string? thumbCss = null;
			string? scaleCss = null;
			using var png = texture?.SaveToPngBytes();
			if (texture is not null && png?.GetSize() is > 0 and var size)
			{
				var data = System.Convert.ToBase64String(png.GetRegionSpan<byte>(0, size));
				var width = texture.GetWidth();
				var height = texture.GetHeight();
				// GTK draws the thumb as a CSS node, so the image becomes its background. The thumb
				// overflows the thin trough, so the scale's padding reserves room for its height.
				thumbCss = string.Create(CultureInfo.InvariantCulture,
					$"background-color: transparent; background-image: url(\"data:image/png;base64,{data}\"); background-size: {width}px {height}px; background-position: center; background-repeat: no-repeat; min-width: {width}px; min-height: {height}px; margin: -{height / 2}px 0; border: none; border-radius: 0; box-shadow: none; outline: none;");
				scaleCss = string.Create(CultureInfo.InvariantCulture, $"padding-top: {height / 2}px; padding-bottom: {height / 2}px;");
			}

			scale.UpdateSelectorCss("* > trough > slider", thumbCss);
			scale.UpdateCss(scaleCss);
		}

		static void UpdateRange(IViewHandler handler, ISlider slider)
		{
			if (handler.PlatformView is not Gtk.Scale scale)
				return;

			var maximum = System.Math.Max(slider.Minimum, slider.Maximum);
			scale.SetRange(slider.Minimum, maximum);
			scale.SetIncrements((maximum - slider.Minimum) / 100, (maximum - slider.Minimum) / 10);
			scale.SetValue(slider.Value);
		}
	}
}
