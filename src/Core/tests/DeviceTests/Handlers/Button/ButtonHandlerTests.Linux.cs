using System.Threading.Tasks;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests
{
	public partial class ButtonHandlerTests
	{
		Gtk.Button GetNativeButton(ButtonHandler buttonHandler) =>
			buttonHandler.PlatformView;

		string GetNativeText(ButtonHandler buttonHandler)
		{
			var button = GetNativeButton(buttonHandler);
			return button.GetLabel() ?? button.FindDescendant<Gtk.Label>()?.GetText();
		}

		Color GetNativeTextColor(ButtonHandler buttonHandler) =>
			GetNativeButton(buttonHandler).GetNativeForegroundColor();

		Thickness GetNativePadding(ButtonHandler buttonHandler)
		{
#pragma warning disable CS0618 // GTK 4.10 deprecated style contexts but they still report computed padding.
			GetNativeButton(buttonHandler).GetStyleContext().GetPadding(out var padding);
#pragma warning restore CS0618
			return new Thickness(padding.Left, padding.Top, padding.Right, padding.Bottom);
		}

		// gtk_widget_activate only clicks realized buttons and emits "clicked" after a short press animation.
		Task PerformClick(IButton button) =>
			InvokeOnMainThreadAsync(async () =>
			{
				var platformButton = GetNativeButton(CreateHandler<ButtonHandler>(button));
				await platformButton.AttachAndRun(async () =>
				{
					platformButton.Activate();
					await Task.Delay(500);
				});
			});
	}
}
