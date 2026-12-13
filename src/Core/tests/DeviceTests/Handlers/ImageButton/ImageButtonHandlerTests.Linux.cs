using System.Threading.Tasks;

namespace Microsoft.Maui.DeviceTests
{
	public partial class ImageButtonHandlerTests
	{
		Gtk.Button GetPlatformImageButton(ImageButtonHandler imageButtonHandler) =>
			imageButtonHandler.PlatformView;

		Task PerformClick(IImageButton button) =>
			InvokeOnMainThreadAsync(async () =>
			{
				var platformButton = GetPlatformImageButton(CreateHandler(button));
				await platformButton.AttachAndRun(async () =>
				{
					platformButton.Activate();
					await Task.Delay(500);
				});
			});

		bool ImageSourceLoaded(ImageButtonHandler imageButtonHandler) =>
			(GetPlatformImageButton(imageButtonHandler).GetChild() as Gtk.Picture)?.GetPaintable() is not null;
	}
}
