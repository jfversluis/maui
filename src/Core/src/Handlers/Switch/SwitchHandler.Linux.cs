using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class SwitchHandler : ViewHandler<ISwitch, Gtk.Switch>
	{
		protected override Gtk.Switch CreatePlatformView() => Gtk.Switch.New();

		protected override void ConnectHandler(Gtk.Switch platformView)
		{
			base.ConnectHandler(platformView);
			platformView.OnStateSet += OnStateSet;
		}

		protected override void DisconnectHandler(Gtk.Switch platformView)
		{
			platformView.OnStateSet -= OnStateSet;
			base.DisconnectHandler(platformView);
		}

		bool OnStateSet(Gtk.Switch sender, Gtk.Switch.StateSetSignalArgs args)
		{
			if (VirtualView is { } virtualView && virtualView.IsOn != args.State)
				virtualView.IsOn = args.State;
			return false;
		}

		public static void MapIsOn(ISwitchHandler handler, ISwitch view)
		{
			if (handler.PlatformView is { } platformView && platformView.GetActive() != view.IsOn)
				platformView.SetActive(view.IsOn);
		}

		public static void MapTrackColor(ISwitchHandler handler, ISwitch view) =>
			handler.PlatformView?.UpdateCss(view.TrackColor is { } color
				? $"background-color: {color.ToCssColor()}; background-image: none;"
				: null);

		public static void MapThumbColor(ISwitchHandler handler, ISwitch view) =>
			handler.PlatformView?.UpdateSelectorCss("* > slider", view.ThumbColor is { } color
				? $"background-color: {color.ToCssColor()}; background-image: none;"
				: null);
	}
}
