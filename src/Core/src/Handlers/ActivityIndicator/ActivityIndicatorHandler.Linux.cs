using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ActivityIndicatorHandler : ViewHandler<IActivityIndicator, Gtk.Spinner>
	{
		// GTK's default theme spins the whole widget with a CSS transform, which also rotates the
		// background across a MAUI spinner that fills its row. Rotate only the icon instead.
		static Gtk.CssProvider? s_spinProvider;

		protected override Gtk.Spinner CreatePlatformView()
		{
			var spinner = Gtk.Spinner.New();
			if (s_spinProvider is null)
			{
				s_spinProvider = Gtk.CssProvider.New();
				s_spinProvider.LoadFromString(
					"@keyframes maui-spinner-spin { to { -gtk-icon-transform: rotate(1turn); } } " +
					"spinner:checked { animation: maui-spinner-spin 1s linear infinite; transform: none; }");
			}
#pragma warning disable CS0618 // GTK 4.10 deprecated style contexts but still requires them for per-widget providers.
			spinner.GetStyleContext().AddProvider(s_spinProvider, Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION);
#pragma warning restore CS0618
			return spinner;
		}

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
