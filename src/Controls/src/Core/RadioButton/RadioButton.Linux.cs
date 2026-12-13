#nullable disable
using Microsoft.Maui.Controls.Internals;

namespace Microsoft.Maui.Controls
{
	public partial class RadioButton
	{
		public static void MapContent(RadioButtonHandler handler, RadioButton radioButton)
			=> MapContent((IRadioButtonHandler)handler, radioButton);

		public static void MapContent(IRadioButtonHandler handler, RadioButton radioButton)
		{
			var templated = radioButton.ResolveControlTemplate() is not null;
			var platformRadioButton = handler.PlatformView as Gtk.CheckButton;

			// Like the other platforms, View content needs a ControlTemplate; without one the
			// content's string representation is shown.
			if (!templated && radioButton.Content is View && platformRadioButton is not null)
			{
				RadioButtonHandler.ClearContent(handler);
				platformRadioButton.SetLabel(radioButton.ContentAsString() ?? string.Empty);
			}
			else
			{
				RadioButtonHandler.MapContent(handler, radioButton);
			}

			if (platformRadioButton is null)
				return;

			// The control template draws its own check mark.
			RadioButtonHandler.SetIndicatorVisible(platformRadioButton, !templated);

			if (!templated &&
				radioButton.TextTransform is TextTransform.Lowercase or TextTransform.Uppercase)
			{
				platformRadioButton.SetLabel(TextTransformUtilities.GetTransformedText(radioButton.ContentAsString(), radioButton.TextTransform));
			}
		}
	}
}
