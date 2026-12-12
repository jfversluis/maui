using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class CheckBoxHandler : ViewHandler<ICheckBox, Gtk.CheckButton>
	{
		protected override Gtk.CheckButton CreatePlatformView() => Gtk.CheckButton.New();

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
			if (VirtualView is { } virtualView && virtualView.IsChecked != sender.GetActive())
				virtualView.IsChecked = sender.GetActive();
		}

		public static partial void MapIsChecked(ICheckBoxHandler handler, ICheckBox check)
		{
			if (handler.PlatformView is { } platformView && platformView.GetActive() != check.IsChecked)
				platformView.SetActive(check.IsChecked);
		}

		public static partial void MapForeground(ICheckBoxHandler handler, ICheckBox check) =>
			handler.PlatformView?.UpdateCss(check.Foreground is SolidPaint { Color: { } color } ? $"color: {color.ToCssColor()};" : null);
	}
}
