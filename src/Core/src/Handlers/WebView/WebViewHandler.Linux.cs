using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	// TODO: Linux parity gaps: Navigating cannot cancel link clicks inside the page (only
	// navigations started through the handler), and ProcessTerminated is not raised.
	public partial class WebViewHandler : ViewHandler<IWebView, WebKit.WebView>
	{
		static bool s_moduleInitialized;

		WebNavigationEvent _currentNavigationEvent = WebNavigationEvent.NewPage;
		string _lastUrl = "about:blank";
		int _loadVersion;
		WebViewDelegate? _delegate;

		protected override WebKit.WebView CreatePlatformView()
		{
			EnsureWebKitInitialized();
			var webView = WebKit.WebView.New();
			webView.GetSettings().SetEnableJavascript(true);
			webView.SetHexpand(true);
			webView.SetVexpand(true);
			return webView;
		}

		protected override void ConnectHandler(WebKit.WebView platformView)
		{
			base.ConnectHandler(platformView);
			WebViewSignals.LoadChanged.Connect(platformView, OnLoadChanged);
			WebViewSignals.LoadFailed.Connect(platformView, OnLoadFailed);
		}

		protected override void DisconnectHandler(WebKit.WebView platformView)
		{
			WebViewSignals.LoadChanged.Disconnect(platformView, OnLoadChanged);
			WebViewSignals.LoadFailed.Disconnect(platformView, OnLoadFailed);
			base.DisconnectHandler(platformView);
		}

		internal static void EnsureWebKitInitialized()
		{
			if (s_moduleInitialized)
				return;

			s_moduleInitialized = true;
			WebKit.Module.Initialize();

			// Relative URLs resolve to the app directory (see ResolveUrl). The bubblewrap-sandboxed
			// web process reads some of those resources itself (for example GStreamer media), so
			// it needs read-only access before the default context spawns its first web process.
			WebKit.WebContext.GetDefault().AddPathToSandbox(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), true);
		}

		public static void MapSource(IWebViewHandler handler, IWebView webView)
		{
			if (handler is not WebViewHandler platformHandler)
				return;

			if (webView.Source is null)
			{
				platformHandler.LoadHtml(string.Empty, null);
				return;
			}

			webView.Source.Load(platformHandler._delegate ??= new WebViewDelegate(platformHandler));
		}

		public static void MapUserAgent(IWebViewHandler handler, IWebView webView)
		{
			var settings = handler.PlatformView?.GetSettings();
			if (settings is null)
				return;

			if (!string.IsNullOrEmpty(webView.UserAgent))
				settings.SetUserAgent(webView.UserAgent);
			else
				settings.SetUserAgentWithApplicationDetails(null, null);
		}

		public static void MapGoBack(IWebViewHandler handler, IWebView webView, object? arg)
		{
			if (handler is not WebViewHandler platformHandler || handler.PlatformView is not { } platformView || !platformView.CanGoBack())
				return;

			platformHandler._currentNavigationEvent = WebNavigationEvent.Back;
			if (webView.Navigating(WebNavigationEvent.Back, platformHandler._lastUrl))
				return;

			platformView.GoBack();
		}

		public static void MapGoForward(IWebViewHandler handler, IWebView webView, object? arg)
		{
			if (handler is not WebViewHandler platformHandler || handler.PlatformView is not { } platformView || !platformView.CanGoForward())
				return;

			platformHandler._currentNavigationEvent = WebNavigationEvent.Forward;
			if (webView.Navigating(WebNavigationEvent.Forward, platformHandler._lastUrl))
				return;

			platformView.GoForward();
		}

		public static void MapReload(IWebViewHandler handler, IWebView webView, object? arg)
		{
			if (handler is not WebViewHandler platformHandler || handler.PlatformView is not { } platformView)
				return;

			platformHandler._currentNavigationEvent = WebNavigationEvent.Refresh;
			if (webView.Navigating(WebNavigationEvent.Refresh, platformHandler._lastUrl))
				return;

			platformView.Reload();
		}

		public static void MapEval(IWebViewHandler handler, IWebView webView, object? arg)
		{
			if (handler is not WebViewHandler platformHandler || arg is not string script || string.IsNullOrWhiteSpace(script))
				return;

			_ = platformHandler.EvaluateAndDiscardAsync(script);
		}

		public static void MapEvaluateJavaScriptAsync(IWebViewHandler handler, IWebView webView, object? arg)
		{
			if (arg is not EvaluateJavaScriptAsyncRequest request)
				return;

			if (handler.PlatformView is not { } platformView)
			{
				request.TrySetCanceled();
				return;
			}

			request.RunAndReport(platformView.EvaluateJavaScriptToStringAsync(request.Script).ContinueWith(
				// Match iOS/Android: a JavaScript undefined or null result is reported as "null".
				t => t.Result is null or "undefined" ? "null" : t.Result,
				TaskContinuationOptions.ExecuteSynchronously));
		}

		async Task EvaluateAndDiscardAsync(string script)
		{
			try
			{
				await PlatformView.RunJavaScriptAsync(script);
			}
			catch (Exception ex)
			{
				MauiContext?.CreateLogger<WebViewHandler>()?.LogWarning(ex, "WebView Eval failed");
			}
		}

		void OnLoadChanged(WebKit.WebView sender, WebViewSignals.LoadChangedArgs args)
		{
			using var signalArgs = args;
			UpdateNavigationState();

			if (args.LoadEvent == WebKit.LoadEvent.Finished)
			{
				var uri = sender.GetUri();
				if (!string.IsNullOrEmpty(uri))
					_lastUrl = uri;

				var navigationEvent = _currentNavigationEvent;
				_currentNavigationEvent = WebNavigationEvent.NewPage;
				if (VirtualView?.Cookies is null)
					VirtualView?.Navigated(navigationEvent, _lastUrl, WebNavigationResult.Success);
				else
					_ = NavigatedAfterCookieSyncAsync(navigationEvent, _lastUrl);
			}
		}

		async Task NavigatedAfterCookieSyncAsync(WebNavigationEvent navigationEvent, string url)
		{
			await SyncPlatformCookiesToVirtualViewAsync(url);
			VirtualView?.Navigated(navigationEvent, url, WebNavigationResult.Success);
		}

		bool OnLoadFailed(WebKit.WebView sender, WebViewSignals.LoadFailedArgs args)
		{
			using var signalArgs = args;
			UpdateNavigationState();
			var failedUrl = string.IsNullOrWhiteSpace(args.FailingUri) ? _lastUrl : args.FailingUri;
			VirtualView?.Navigated(_currentNavigationEvent, failedUrl, WebNavigationResult.Failure);
			_currentNavigationEvent = WebNavigationEvent.NewPage;
			return false;
		}

		void UpdateNavigationState()
		{
			if (VirtualView is null || PlatformView is null)
				return;

			VirtualView.CanGoBack = PlatformView.CanGoBack();
			VirtualView.CanGoForward = PlatformView.CanGoForward();
		}

		void LoadHtml(string? html, string? baseUrl)
		{
			if (PlatformView is null || VirtualView is null)
				return;

			_currentNavigationEvent = WebNavigationEvent.NewPage;
			_lastUrl = string.IsNullOrWhiteSpace(baseUrl) ? "about:blank" : baseUrl;

			if (VirtualView.Navigating(WebNavigationEvent.NewPage, _lastUrl))
				return;

			_loadVersion++;
			PlatformView.LoadHtml(html ?? string.Empty, ResolveBaseUrl(baseUrl));
		}

		// Like the iOS bundle path and Android's file:///android_asset/, HTML without a base URL
		// resolves relative resources against the app package directory, where MauiAssets are deployed.
		// A base URL with a scheme is used as is; any other value is a directory path.
		internal static string ResolveBaseUrl(string? baseUrl)
		{
			if (string.IsNullOrWhiteSpace(baseUrl))
				return ToDirectoryUri(AppContext.BaseDirectory);

			if (baseUrl.Contains("://", StringComparison.Ordinal) || baseUrl.StartsWith("about:", StringComparison.Ordinal))
				return baseUrl;

			return ToDirectoryUri(Path.Combine(AppContext.BaseDirectory, baseUrl));

			static string ToDirectoryUri(string path) =>
				new Uri(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar).AbsoluteUri;
		}

		// A URL without a scheme names a file in the app package, as on iOS and Android.
		internal static string ResolveUrl(string url)
		{
			if (url.Contains(':', StringComparison.Ordinal))
				return url;

			return new Uri(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, url))).AbsoluteUri;
		}

		void LoadUrl(string? url)
		{
			if (PlatformView is null || VirtualView is null || string.IsNullOrWhiteSpace(url))
				return;

			_currentNavigationEvent = WebNavigationEvent.NewPage;
			_lastUrl = url;

			if (VirtualView.Navigating(WebNavigationEvent.NewPage, _lastUrl))
				return;

			var resolvedUrl = ResolveUrl(url);
			var loadVersion = ++_loadVersion;
			if (VirtualView.Cookies is { } cookieJar && TryCreateCookieUri(resolvedUrl, out var cookieUri))
				_ = LoadUrlWithCookiesAsync(resolvedUrl, cookieUri, cookieJar, loadVersion);
			else
				PlatformView.LoadUri(resolvedUrl);
		}

		// Like Android and iOS, cookies from IWebView.Cookies are copied into the platform cookie
		// store before the page loads, and cookies the page set are copied back after it loads.
		async Task LoadUrlWithCookiesAsync(string url, Uri cookieUri, CookieContainer cookieJar, int loadVersion)
		{
			try
			{
				await PlatformView.AddCookiesAsync(cookieUri, cookieJar.GetCookies(cookieUri));
			}
			catch (Exception ex)
			{
				MauiContext?.CreateLogger<WebViewHandler>()?.LogWarning(ex, "Syncing WebView cookies failed");
			}

			if (loadVersion == _loadVersion && PlatformView is { } platformView)
				platformView.LoadUri(url);
		}

		async Task SyncPlatformCookiesToVirtualViewAsync(string url)
		{
			if (VirtualView?.Cookies is not { } cookieJar || PlatformView is not { } platformView || !TryCreateCookieUri(url, out var cookieUri))
				return;

			try
			{
				foreach (var cookie in await platformView.GetCookiesAsync(cookieUri))
				{
					var existing = cookieJar.GetCookies(cookieUri)[cookie.Name];
					if (existing is null || existing.Value != cookie.Value)
						cookieJar.Add(cookieUri, cookie);
				}
			}
			catch (Exception ex)
			{
				MauiContext?.CreateLogger<WebViewHandler>()?.LogWarning(ex, "Syncing WebView cookies failed");
			}
		}

		static bool TryCreateCookieUri(string url, [NotNullWhen(true)] out Uri? uri) =>
			Uri.TryCreate(url, UriKind.Absolute, out uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

		sealed class WebViewDelegate : IWebViewDelegate
		{
			readonly WeakReference<WebViewHandler> _handler;

			public WebViewDelegate(WebViewHandler handler) => _handler = new(handler);

			public void LoadHtml(string? html, string? baseUrl)
			{
				if (_handler.TryGetTarget(out var handler))
					handler.LoadHtml(html, baseUrl);
			}

			public void LoadUrl(string? url)
			{
				if (_handler.TryGetTarget(out var handler))
					handler.LoadUrl(url);
			}
		}
	}
}
