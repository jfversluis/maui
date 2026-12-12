using System.Diagnostics;
using Microsoft.AspNetCore.Components.WebView.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platforms.Linux.Gtk4.BlazorWebView;
using Microsoft.Maui.Platforms.Linux.Gtk4.Hosting;
using Microsoft.Maui.Platforms.Linux.Gtk4.Platform;

namespace Microsoft.Maui.Platforms.Linux.Gtk4.Tests;

[Collection("GTK runtime")]
public class BlazorWebViewSizingTests(ITestOutputHelper output)
{
	[GtkRuntimeFact]
	public void PageContentBlazorWebView_FollowsWindowResize()
	{
		var host = new Host(output);
		host.Run([]);
		Assert.Null(host.Failure);
		Assert.True(host.Completed);
	}

	public sealed class SizingApp : Application
	{
		public Microsoft.AspNetCore.Components.WebView.Maui.BlazorWebView WebView { get; } = new();

		protected override Window CreateWindow(IActivationState? activationState) =>
			new(new ContentPage { Content = WebView }) { Width = 1024, Height = 768 };
	}

	sealed class Host(ITestOutputHelper output) : GtkMauiApplication
	{
		public Exception? Failure { get; set; }
		public bool Completed { get; set; }
		protected override bool CreateDesktopEntry => false;
		protected override string ApplicationId => "org.maui.tests.blazorsizing";

		protected override MauiApp CreateMauiApp()
		{
			var builder = MauiApp.CreateBuilder().UseMauiAppLinuxGtk4<SizingApp>();
			builder.Services.AddLinuxGtk4BlazorWebView();
			return builder.Build();
		}

		protected override void OnStarted()
		{
			var app = (SizingApp)Application;
			var window = (Gtk.Window)app.Windows[0].Handler!.PlatformView!;
			var steps = new Queue<(int Width, int Height)>([(1024, 768), (600, 450), (1100, 700), (500, 400)]);
			var (width, height) = steps.Dequeue();
			window.SetDefaultSize(width, height);
			var clock = Stopwatch.StartNew();
			GLib.Functions.TimeoutAdd(0, 50, () =>
			{
				try
				{
					var native = (Gtk.Widget)app.WebView.Handler!.PlatformView!;
					var converged = window.GetAllocatedWidth() == width &&
						window.GetAllocatedHeight() == height &&
						native.GetAllocatedWidth() == width &&
						native.GetAllocatedHeight() == height &&
						app.WebView.Width == width && app.WebView.Height == height;
					if (!converged && clock.Elapsed < TimeSpan.FromSeconds(5))
						return true;

					output.WriteLine($"expected {width}x{height}; window {window.GetAllocatedWidth()}x{window.GetAllocatedHeight()}; native {native.GetAllocatedWidth()}x{native.GetAllocatedHeight()}; virtual {app.WebView.Width}x{app.WebView.Height}");
					Assert.True(converged, $"BlazorWebView did not follow the window to {width}x{height}.");
					if (steps.TryDequeue(out var next))
					{
						(width, height) = next;
						window.SetDefaultSize(width, height);
						clock.Restart();
						return true;
					}
					Completed = true;
				}
				catch (Exception ex)
				{
					Failure = ex;
				}
				window.Close();
				return false;
			});
		}
	}
}
