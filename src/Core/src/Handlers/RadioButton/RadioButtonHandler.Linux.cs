using System;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class RadioButtonHandler : ViewHandler<IRadioButton, Gtk.CheckButton>
	{
		// GTK only draws a radio indicator for grouped check buttons. Group exclusivity is
		// managed by Controls, so each button joins its own private group.
		Gtk.CheckButton? _groupAnchor;

		protected override Gtk.CheckButton CreatePlatformView()
		{
			var radioButton = Gtk.CheckButton.New();
			_groupAnchor = Gtk.CheckButton.New();
			radioButton.SetGroup(_groupAnchor);
			// Grouping changes only the indicator; GTK still reports a check box to assistive technologies.
			radioButton.AccessibleRole = Gtk.AccessibleRole.Radio;
			return radioButton;
		}

		protected override void ConnectHandler(Gtk.CheckButton platformView)
		{
			base.ConnectHandler(platformView);
			platformView.OnToggled += OnToggled;
		}

		protected override void DisconnectHandler(Gtk.CheckButton platformView)
		{
			platformView.OnToggled -= OnToggled;
			base.DisconnectHandler(platformView);
		}

		void OnToggled(Gtk.CheckButton sender, EventArgs args)
		{
			if (VirtualView is { } radioButton && radioButton.IsChecked != sender.GetActive())
				radioButton.IsChecked = sender.GetActive();
		}

		public static void MapBackground(IRadioButtonHandler handler, IRadioButton radioButton) =>
			handler.PlatformView?.UpdateBackground(radioButton);

		public static void MapIsChecked(IRadioButtonHandler handler, IRadioButton radioButton)
		{
			if (handler.PlatformView is { } platformView && platformView.GetActive() != radioButton.IsChecked)
				platformView.SetActive(radioButton.IsChecked);
		}

		public static void MapContent(IRadioButtonHandler handler, IRadioButton radioButton)
		{
			if (handler.PlatformView is not { } platformView)
				return;

			if (radioButton.PresentedContent is IView view && handler.MauiContext is { } context)
			{
				platformView.SetChild(view.ToPlatform(context));
				return;
			}

			platformView.SetChild(null);
			platformView.SetLabel(radioButton.Content?.ToString() ?? string.Empty);
		}

		public static void MapTextColor(IRadioButtonHandler handler, ITextStyle textStyle) =>
			handler.PlatformView?.UpdateTextColor(textStyle);

		public static void MapCharacterSpacing(IRadioButtonHandler handler, ITextStyle textStyle) =>
			handler.PlatformView?.UpdateCharacterSpacing(textStyle);

		public static void MapFont(IRadioButtonHandler handler, ITextStyle textStyle) =>
			handler.PlatformView?.UpdateFont(textStyle, handler.GetRequiredService<IFontManager>());

		public static void MapStrokeColor(IRadioButtonHandler handler, IRadioButton radioButton) =>
			handler.PlatformView?.UpdateSelectorCss("* > radio",
				radioButton.StrokeColor is { } color ? $"border-color: {color.ToCssColor()};" : null);

		public static void MapStrokeThickness(IRadioButtonHandler handler, IRadioButton radioButton) =>
			handler.PlatformView?.UpdateSelectorCss("* > radio",
				radioButton.StrokeThickness >= 0
					? $"border-width: {WidgetCssExtensions.CssPx(radioButton.StrokeThickness)}; border-style: solid;"
					: null);

		public static void MapCornerRadius(IRadioButtonHandler handler, IRadioButton radioButton)
		{
			// The radio indicator is always circular on GTK.
		}
	}
}
