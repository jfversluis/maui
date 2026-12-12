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
			RadioButtonHandler.MapContent(handler, radioButton);

			if (radioButton.ResolveControlTemplate() is null &&
				radioButton.TextTransform is TextTransform.Lowercase or TextTransform.Uppercase &&
				radioButton.Content is not View &&
				handler.PlatformView is Gtk.CheckButton platformRadioButton)
			{
				platformRadioButton.SetLabel(TextTransformUtilities.GetTransformedText(radioButton.Content?.ToString(), radioButton.TextTransform));
			}
		}
	}
}
