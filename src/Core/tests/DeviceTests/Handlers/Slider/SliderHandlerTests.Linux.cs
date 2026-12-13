using System.Threading.Tasks;
using Microsoft.Maui.DeviceTests.Stubs;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Xunit;

namespace Microsoft.Maui.DeviceTests
{
	public partial class SliderHandlerTests
	{
		[Fact(DisplayName = "ThumbImageSource Draws The Image")]
		public async Task ThumbImageSourceDrawsTheImage()
		{
			var slider = new SliderStub
			{
				Maximum = 1,
				Value = 0.5,
				ThumbImageSource = new FileImageSourceStub("red.png")
			};

			await InvokeOnMainThreadAsync(async () =>
			{
				var handler = CreateHandler<SliderHandler>(slider);
				var platformView = handler.PlatformView;
				platformView.SetSizeRequest(200, -1);

				await SliderHandler.MapThumbImageSourceAsync(handler, slider);

				// The thumb overflows the scale's content box into its padding, so capture the parent.
				await platformView.AttachAndRun(() => platformView.GetParent()!.AssertContainsColor(Colors.Red, MauiContext));
			});
		}

		Gtk.Scale GetNativeSlider(SliderHandler sliderHandler) =>
			sliderHandler.PlatformView;

		double GetNativeProgress(SliderHandler sliderHandler) =>
			GetNativeSlider(sliderHandler).GetValue();

		double GetNativeMinimum(SliderHandler sliderHandler) =>
			GetNativeSlider(sliderHandler).GetAdjustment().GetLower();

		double GetNativeMaximum(SliderHandler sliderHandler) =>
			GetNativeSlider(sliderHandler).GetAdjustment().GetUpper();
	}
}
