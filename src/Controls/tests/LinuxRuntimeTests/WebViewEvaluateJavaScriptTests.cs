using Microsoft.Maui.Controls;
using Microsoft.Maui.Hosting;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class WebViewEvaluateJavaScriptTests(ITestOutputHelper output)
{
	[GtkRuntimeFact]
	public void EvaluateJavaScriptAsync_ReturnsScriptResults()
	{
		var host = new Host(output);
		host.Run([]);
		Assert.Null(host.Failure);
		Assert.True(host.Completed);
	}

	public sealed class EvaluateApp : Application
	{
		public WebView WebView { get; } = new()
		{
			Source = new HtmlWebViewSource { Html = "<html><body><h1 id='title'>Hello</h1></body></html>" },
		};

		protected override Window CreateWindow(IActivationState? activationState) =>
			new(new ContentPage { Content = WebView }) { Width = 640, Height = 480 };
	}

	sealed class Host(ITestOutputHelper output) : RuntimeTestApplication
	{
		public Exception? Failure { get; set; }
		public bool Completed { get; set; }
		protected override string ApplicationId => "org.maui.tests.webvieweval";

		protected override MauiAppBuilder CreateMauiAppBuilder() =>
			MauiApp.CreateBuilder().UseMauiApp<EvaluateApp>();

		protected override void OnStarted()
		{
			var app = (EvaluateApp)Application;
			var window = (Gtk.Window)app.Windows[0].Handler!.PlatformView!;
			var started = false;

			GLib.Functions.TimeoutAdd(0, 20000, () =>
			{
				Failure ??= new TimeoutException("WebView evaluation did not complete.");
				window.Close();
				return false;
			});

			app.WebView.Navigated += async (_, args) =>
			{
				if (started)
					return;
				started = true;
				try
				{
					output.WriteLine($"Navigated: {args.Result}");
					Assert.Equal("This string came from Javascript!", await app.WebView.EvaluateJavaScriptAsync(
						"var test = function(){ return 'This string came from Javascript!'; }; test();"));
					Assert.Equal("Hello", await app.WebView.EvaluateJavaScriptAsync("document.getElementById('title').textContent"));
					Assert.Equal("42", await app.WebView.EvaluateJavaScriptAsync("6 * 7"));
					Assert.Null(await app.WebView.EvaluateJavaScriptAsync("undefined"));
					Completed = true;
				}
				catch (Exception ex)
				{
					Failure = ex;
				}
				window.Close();
			};
		}
	}
}
