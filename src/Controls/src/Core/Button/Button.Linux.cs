#nullable disable
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Controls.Platform;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls
{
	public partial class Button
	{
		/// <summary>
		/// Maps the abstract <see cref="Text"/> property to the platform implementation.
		/// </summary>
		/// <param name="handler">The handler associated to this control.</param>
		/// <param name="button">The abstract control that is being mapped.</param>
		public static void MapText(ButtonHandler handler, Button button) =>
			MapText((IButtonHandler)handler, button);

		/// <summary>
		/// Maps the abstract <see cref="LineBreakMode"/> property to the platform implementation.
		/// </summary>
		/// <param name="handler">The handler associated to this control.</param>
		/// <param name="button">The abstract control that is being mapped.</param>
		public static void MapLineBreakMode(ButtonHandler handler, Button button) =>
			MapLineBreakMode((IButtonHandler)handler, button);

		public static void MapText(IButtonHandler handler, Button button)
		{
			if (handler.PlatformView is not Gtk.Button platformButton)
				return;

			platformButton.UpdateText(TextTransformUtilities.GetTransformedText(button.Text, button.TextTransform));
			MapLineBreakMode(handler, button);
		}

		public static void MapLineBreakMode(IButtonHandler handler, Button button)
		{
			if (handler.PlatformView is not Gtk.Button platformButton)
				return;

			var label = platformButton.GetChild() switch
			{
				Gtk.Label l => l,
				Gtk.Box box => box.GetLastChild() as Gtk.Label,
				_ => null,
			};

			label?.UpdateLineBreakMode(button.LineBreakMode, 0);
		}
	}
}
