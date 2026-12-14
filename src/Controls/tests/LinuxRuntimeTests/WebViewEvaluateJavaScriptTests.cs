using System.IO;
using System.Net;
using System.Net.Sockets;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Hosting;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class WebViewEvaluateJavaScriptTests(ITestOutputHelper output)
{
	[GtkRuntimeFact]
	public void EvaluateJavaScriptAsync_ReturnsScriptResults()
	{
		Run(
			new HtmlWebViewSource { Html = "<html><body><h1 id='title'>Hello</h1></body></html>" },
			async webView =>
			{
				Assert.Equal("This string came from Javascript!", await webView.EvaluateJavaScriptAsync(
					"var test = function(){ return 'This string came from Javascript!'; }; test();"));
				Assert.Equal("Hello", await webView.EvaluateJavaScriptAsync("document.getElementById('title').textContent"));
				Assert.Equal("42", await webView.EvaluateJavaScriptAsync("6 * 7"));
				Assert.Null(await webView.EvaluateJavaScriptAsync("undefined"));
			});
	}

	[GtkRuntimeFact]
	public void RelativeUrlSource_LoadsAppPackageFile()
	{
		var name = $"webview-relative-{Guid.NewGuid():N}.html";
		var path = Path.Combine(AppContext.BaseDirectory, name);
		File.WriteAllText(path, "<html><head><title>Packaged page</title></head><body></body></html>");
		try
		{
			Run(
				new UrlWebViewSource { Url = name },
				async webView => Assert.Equal("Packaged page", await webView.EvaluateJavaScriptAsync("document.title")),
				expectSuccess: true);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[GtkRuntimeFact]
	public void HtmlSourceWithoutBaseUrl_ResolvesRelativeResourcesFromAppPackage()
	{
		var name = $"webview-relative-{Guid.NewGuid():N}.js";
		var path = Path.Combine(AppContext.BaseDirectory, name);
		File.WriteAllText(path, "window.packagedScript = 'loaded';");
		try
		{
			Run(
				new HtmlWebViewSource { Html = $"<html><head><script src='{name}'></script></head><body></body></html>" },
				async webView => Assert.Equal("loaded", await webView.EvaluateJavaScriptAsync("window.packagedScript")));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[GtkRuntimeFact]
	public void HtmlSourceWithoutBaseUrl_LoadsPackagedMediaInSandboxedWebProcess()
	{
		var name = $"webview-media-{Guid.NewGuid():N}.wav";
		var path = Path.Combine(AppContext.BaseDirectory, name);
		WriteSilentWav(path, sampleRate: 8000, seconds: 1);
		try
		{
			Run(
				new HtmlWebViewSource { Html = $"<html><body><audio id='media' preload='auto' src='{name}'></audio></body></html>" },
				async webView =>
				{
					string? state = null;
					for (var i = 0; i < 50; i++)
					{
						state = await webView.EvaluateJavaScriptAsync(
							"(function(){ var m = document.getElementById('media'); return m.error ? 'error:' + m.error.code : (m.readyState >= 1 ? 'duration:' + Math.round(m.duration) : 'pending'); })()");
						if (state != "pending")
							break;
						await Task.Delay(100);
					}

					Assert.Equal("duration:1", state);
				});
		}
		finally
		{
			File.Delete(path);
		}
	}

	[GtkRuntimeFact]
	public void Cookies_AreSentToPageAndPageCookiesAreCopiedBack()
	{
		var port = GetFreePort();
		var url = $"http://localhost:{port}/";
		using var listener = new HttpListener();
		listener.Prefixes.Add(url);
		listener.Start();
		string? requestCookies = null;
		_ = Task.Run(async () =>
		{
			while (listener.IsListening)
			{
				HttpListenerContext context;
				try
				{
					context = await listener.GetContextAsync();
				}
				catch (Exception)
				{
					return;
				}

				requestCookies ??= context.Request.Headers["Cookie"];
				var body = "<html><body><script>document.cookie = 'FromPage=set-by-page; path=/';</script></body></html>"u8.ToArray();
				context.Response.ContentType = "text/html";
				context.Response.ContentLength64 = body.Length;
				await context.Response.OutputStream.WriteAsync(body);
				context.Response.Close();
			}
		});

		var cookies = new CookieContainer();
		cookies.Add(new Cookie("MauiCookie", "from-maui", "/", "localhost"));
		Run(
			new UrlWebViewSource { Url = url },
			async webView =>
			{
				Assert.Equal("MauiCookie=from-maui", requestCookies);
				Assert.Contains("MauiCookie=from-maui", await webView.EvaluateJavaScriptAsync("document.cookie"), StringComparison.Ordinal);
				Assert.Equal("set-by-page", cookies.GetCookies(new Uri(url))["FromPage"]?.Value);
			},
			expectSuccess: true,
			configure: webView => webView.Cookies = cookies);
	}

	static int GetFreePort()
	{
		using var socket = new TcpListener(IPAddress.Loopback, 0);
		socket.Start();
		return ((IPEndPoint)socket.LocalEndpoint).Port;
	}

	static void WriteSilentWav(string path, int sampleRate, int seconds)
	{
		var dataLength = sampleRate * seconds;
		using var writer = new BinaryWriter(File.Create(path));
		writer.Write("RIFF"u8);
		writer.Write(36 + dataLength);
		writer.Write("WAVEfmt "u8);
		writer.Write(16);
		writer.Write((short)1);
		writer.Write((short)1);
		writer.Write(sampleRate);
		writer.Write(sampleRate);
		writer.Write((short)1);
		writer.Write((short)8);
		writer.Write("data"u8);
		writer.Write(dataLength);
		for (var i = 0; i < dataLength; i++)
			writer.Write((byte)128);
	}

	void Run(WebViewSource source, Func<WebView, Task> assertions, bool expectSuccess = false, Action<WebView>? configure = null)
	{
		var webView = new WebView();
		configure?.Invoke(webView);
		webView.Source = source;
		var host = new Host(output, webView, assertions, expectSuccess);
		host.Run([]);
		Assert.Null(host.Failure);
		Assert.True(host.Completed);
	}

	public sealed class TestApp(WebView webView) : Application
	{
		public WebView WebView { get; } = webView;

		protected override Window CreateWindow(IActivationState? activationState) =>
			new(new ContentPage { Content = WebView }) { Width = 640, Height = 480 };
	}

	sealed class Host(ITestOutputHelper output, WebView webView, Func<WebView, Task> assertions, bool expectSuccess) : RuntimeTestApplication
	{
		public Exception? Failure { get; set; }
		public bool Completed { get; set; }
		protected override string ApplicationId => "org.maui.tests.webvieweval";

		protected override MauiAppBuilder CreateMauiAppBuilder()
		{
			var builder = MauiApp.CreateBuilder();
			builder.UseMauiApp(_ => new TestApp(webView));
			return builder;
		}

		protected override void OnStarted()
		{
			var app = (TestApp)Application;
			var window = (Gtk.Window)app.Windows[0].Handler!.PlatformView!;
			var started = false;

			GLib.Functions.TimeoutAdd(0, 20000, () =>
			{
				Failure ??= new TimeoutException("WebView assertions did not complete.");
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
					output.WriteLine($"Navigated: {args.Url} {args.Result}");
					if (expectSuccess)
						Assert.Equal(WebNavigationResult.Success, args.Result);
					await assertions(app.WebView);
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
