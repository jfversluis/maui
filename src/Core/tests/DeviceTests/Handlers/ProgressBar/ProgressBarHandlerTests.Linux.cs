using System;
using System.Threading.Tasks;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests
{
	public partial class ProgressBarHandlerTests
	{
		Gtk.ProgressBar GetNativeProgressBar(ProgressBarHandler progressBarHandler) =>
			progressBarHandler.PlatformView;

		double GetNativeProgress(ProgressBarHandler progressBarHandler) =>
			GetNativeProgressBar(progressBarHandler).GetFraction();

		// The progress color is applied through CSS on the "progress" node, so check the rendered pixels.
		Task ValidateNativeProgressColor(IProgress progressBar, Color color, Action action = null) =>
			ValidateHasColor(progressBar, color, action);
	}
}
