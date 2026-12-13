using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class RadioButtonHandler : ViewHandler<IRadioButton, Gtk.CheckButton>
	{
		// GTK only draws a radio indicator for grouped check buttons. Group exclusivity is
		// managed by Controls, so each button joins its own private group.
		Gtk.CheckButton? _groupAnchor;

		// Hosts view content (for example a control template root), which GTK cannot lay out itself.
		LayoutPanel? _contentHost;

		// A control template draws its own indicator and border, as on the other platforms.
		bool _templated;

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
			ClearContentHost();
			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			if (_contentHost is { CrossPlatformLayout: not null } host)
				return host.CrossPlatformMeasure(widthConstraint, heightConstraint);

			return base.GetDesiredSize(widthConstraint, heightConstraint);
		}

		public override void PlatformArrange(Rect rect)
		{
			base.PlatformArrange(rect);

			if (_contentHost is { CrossPlatformLayout: not null } host)
				host.CrossPlatformArrange(new Rect(0, 0, rect.Width, rect.Height));
		}

		void ClearContentHost()
		{
			if (_contentHost is not { } host)
				return;

			host.CrossPlatformLayout = null;
			while (host.GetFirstChild() is Gtk.Widget child)
				host.RemoveChild(child);
			_contentHost = null;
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
				var content = view.ToPlatform(context);

				if (handler is RadioButtonHandler radioButtonHandler)
				{
					var host = radioButtonHandler._contentHost ??= LayoutPanel.NewWithProperties([]);
					host.CrossPlatformLayout = radioButton;

					for (var child = host.GetFirstChild(); child is not null;)
					{
						var next = child.GetNextSibling();
						if (child != content)
							host.RemoveChild(child);
						child = next;
					}

					if (content.GetParent() != host)
					{
						if (content.GetParent() is LayoutPanel previousPanel)
							previousPanel.RemoveChild(content);
						else
							content.Unparent();

						host.AddChild(content);
					}

					if (platformView.GetChild() != host)
						platformView.SetChild(host);

					LayoutPanel.InvalidateLayout(host);
					return;
				}

				platformView.SetChild(content);
				return;
			}

			ClearContent(handler);
			platformView.SetLabel(radioButton.Content?.ToString() ?? string.Empty);
		}

		public static void MapTextColor(IRadioButtonHandler handler, ITextStyle textStyle) =>
			handler.PlatformView?.UpdateTextColor(textStyle);

		public static void MapCharacterSpacing(IRadioButtonHandler handler, ITextStyle textStyle) =>
			handler.PlatformView?.UpdateCharacterSpacing(textStyle);

		public static void MapFont(IRadioButtonHandler handler, ITextStyle textStyle) =>
			handler.PlatformView?.UpdateFont(textStyle, handler.GetRequiredService<IFontManager>());

		public static void MapStrokeColor(IRadioButtonHandler handler, IRadioButton radioButton)
		{
			if (handler.PlatformView is { } platformView)
			{
				if (IsTemplated(handler))
					platformView.UpdateCss(null, nameof(ButtonExtensions.UpdateStrokeColor));
				else
					platformView.UpdateStrokeColor(radioButton);
			}
		}

		public static void MapStrokeThickness(IRadioButtonHandler handler, IRadioButton radioButton)
		{
			if (handler.PlatformView is { } platformView)
			{
				if (IsTemplated(handler))
					platformView.UpdateCss(null, nameof(ButtonExtensions.UpdateStrokeThickness));
				else
					platformView.UpdateStrokeThickness(radioButton);
			}
		}

		public static void MapCornerRadius(IRadioButtonHandler handler, IRadioButton radioButton)
		{
			if (handler.PlatformView is { } platformView)
			{
				if (IsTemplated(handler))
					platformView.UpdateCss(null, nameof(ButtonExtensions.UpdateCornerRadius));
				else
					platformView.UpdateCornerRadius(radioButton);
			}
		}

		static bool IsTemplated(IRadioButtonHandler handler) =>
			handler is RadioButtonHandler { _templated: true };

		internal static void ClearContent(IRadioButtonHandler handler)
		{
			(handler as RadioButtonHandler)?.ClearContentHost();
			handler.PlatformView?.SetChild(null);
		}

		internal static void SetTemplated(IRadioButtonHandler handler, bool templated)
		{
			if (handler.PlatformView is not { } platformView)
				return;

			for (var child = platformView.GetFirstChild(); child is not null; child = child.GetNextSibling())
			{
				if (child.GetCssName() is "radio" or "check")
					child.SetVisible(!templated);
			}

			if (handler is not RadioButtonHandler radioButtonHandler || radioButtonHandler._templated == templated)
				return;

			radioButtonHandler._templated = templated;
			if (handler.VirtualView is { } radioButton)
			{
				MapStrokeColor(handler, radioButton);
				MapStrokeThickness(handler, radioButton);
				MapCornerRadius(handler, radioButton);
			}
		}
	}
}
