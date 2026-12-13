using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ActivityIndicatorHandler : ViewHandler<IActivityIndicator, Gtk.Spinner>
	{
		protected override Gtk.Spinner CreatePlatformView() => Gtk.Spinner.New();

		public static partial void MapIsRunning(IActivityIndicatorHandler handler, IActivityIndicator activityIndicator) =>
			handler.PlatformView?.SetSpinning(activityIndicator.IsRunning && activityIndicator.Visibility == Visibility.Visible);

		static void MapVisibilityAndIsRunning(IActivityIndicatorHandler handler, IActivityIndicator activityIndicator)
		{
			ViewHandler.MapVisibility(handler, activityIndicator);
			MapIsRunning(handler, activityIndicator);
		}

		public static partial void MapColor(IActivityIndicatorHandler handler, IActivityIndicator activityIndicator) =>
			handler.PlatformView?.UpdateCss(activityIndicator.Color is { } color ? $"color: {color.ToCssColor()};" : null);
	}
}
