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

		public static void MapThumbImageSource(IViewHandler handler, ISlider slider)
		{
			// GTK draws the slider thumb from CSS; image thumbs are not supported on Linux yet.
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
