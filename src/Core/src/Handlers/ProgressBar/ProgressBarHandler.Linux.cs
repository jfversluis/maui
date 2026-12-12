using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ProgressBarHandler : ViewHandler<IProgress, Gtk.ProgressBar>
	{
		protected override Gtk.ProgressBar CreatePlatformView()
		{
			var progressBar = Gtk.ProgressBar.New();
			progressBar.SetShowText(false);
			return progressBar;
		}

		public static void MapProgress(IProgressBarHandler handler, IProgress progress) =>
			handler.PlatformView?.SetFraction(System.Math.Clamp(progress.Progress, 0, 1));

		public static void MapProgressColor(IProgressBarHandler handler, IProgress progress) =>
			handler.PlatformView?.UpdateSelectorCss("* > trough > progress",
				progress.ProgressColor is { } color ? $"background-color: {color.ToCssColor()}; background-image: none;" : null);
	}
}
