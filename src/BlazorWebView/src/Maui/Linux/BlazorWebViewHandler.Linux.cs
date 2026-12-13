using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.AspNetCore.Components.WebView.Maui
{
	/// <summary>
	/// The Linux (GTK 4 and WebKitGTK) <see cref="ViewHandler"/> for <see cref="BlazorWebView"/>.
	/// </summary>
	public partial class BlazorWebViewHandler : ViewHandler<IBlazorWebView, WebKit.WebView>
	{
		const string ScriptMessageHandlerName = "webwindowinterop";
		const string Scheme = "app";

		const string BlazorInitScript = @"
			window.__receiveMessageCallbacks = [];
			window.__dispatchMessageCallback = function(message) {
				window.__receiveMessageCallbacks.forEach(function(callback) { callback(message); });
			};
			window.external = {
				sendMessage: function(message) {
					window.webkit.messageHandlers.webwindowinterop.postMessage(message);
				},
				receiveMessage: function(callback) {
					window.__receiveMessageCallbacks.push(callback);
				}
			};

			Blazor.start();

			(function () {
				window.onpageshow = function(event) {
					if (event.persisted) {
						window.location.reload();
					}
				};
			})();
		";

		LinuxWebViewManager? _webviewManager;
		WebKit.WebContext? _webContext;
		WebKit.UserContentManager? _userContentManager;
		bool _scriptMessageHandlerRegistered;
		ILogger? _logger;

		internal static string AppOrigin { get; } = Scheme + "://" + BlazorWebView.AppHostAddress + "/";
		internal static Uri AppOriginUri { get; } = new(AppOrigin);

		internal ILogger Logger => _logger ??= Services?.GetService<ILogger<BlazorWebViewHandler>>() ?? NullLogger<BlazorWebViewHandler>.Instance;

		/// <inheritdoc />
		protected override WebKit.WebView CreatePlatformView()
		{
			WebKit.Module.Initialize();

			// Each view owns its context so the app:// scheme callback is released with the view
			// rather than being retained by the default context beyond managed runtime shutdown.
			_webContext = WebKit.WebContext.New();
			_webContext.RegisterUriScheme(Scheme, HandleUriScheme);

			using var contextArgument = new GObject.ConstructArgument("web-context", new GObject.Value(_webContext));
			var webView = WebKit.WebView.NewWithProperties([contextArgument]);
			webView.SetBackgroundColor(new Gdk.RGBA { Red = 0, Green = 0, Blue = 0, Alpha = 0 });

			var settings = webView.GetSettings();
			settings.JavascriptCanAccessClipboard = true;
			settings.EnableBackForwardNavigationGestures = false;
			if (DeveloperTools.Enabled)
				settings.EnableDeveloperExtras = true;
			webView.SetSettings(settings);

			_userContentManager = webView.GetUserContentManager();
			_userContentManager.AddScript(
				WebKit.UserScript.New(
					BlazorInitScript,
					injectedFrames: WebKit.UserContentInjectedFrames.AllFrames,
					injectionTime: WebKit.UserScriptInjectionTime.End,
					allowList: null,
					blockList: null));

			return webView;
		}

		/// <inheritdoc />
		protected override void DisconnectHandler(WebKit.WebView platformView)
		{
			SetScriptMessageHandlerRegistration(register: false);
			DisconnectRootComponents();

			platformView.StopLoading();

			var webContext = _webContext;
			_webContext = null;

			if (_webviewManager != null)
			{
				var disposalTask = _webviewManager
					.DisposeAsync()
					.AsTask();

				if (IsBlockingDisposalEnabled)
				{
					disposalTask
						.GetAwaiter()
						.GetResult();
					webContext?.Dispose();
				}
				else
				{
					// The native context must outlive managed teardown, so it is released afterwards,
					// on the GTK main loop: WebKit objects must not be unreferenced from other threads.
					disposalTask
						.ContinueWith(_ => ReleaseOnMainLoop(webContext), TaskScheduler.Default)
						.FireAndForget(_logger);
				}

				_webviewManager = null;
			}
			else
			{
				webContext?.Dispose();
			}

			_userContentManager = null;
			base.DisconnectHandler(platformView);
		}

		bool RequiredStartupPropertiesSet =>
			HostPage != null &&
			Services != null;

		void SetScriptMessageHandlerRegistration(bool register)
		{
			if (_userContentManager is null || _scriptMessageHandlerRegistered == register)
				return;

			if (register)
			{
				WebViewSignals.ScriptMessageReceived.Connect(_userContentManager, HandleScriptMessage, after: false, detail: ScriptMessageHandlerName);
				_userContentManager.RegisterScriptMessageHandler(ScriptMessageHandlerName, null);
			}
			else
			{
				// The detailed signal connection is independent of the registered JS message handler
				// and must be disconnected before the content manager is released.
				WebViewSignals.ScriptMessageReceived.Disconnect(_userContentManager, HandleScriptMessage);
				_userContentManager.UnregisterScriptMessageHandler(ScriptMessageHandlerName, null);
			}

			_scriptMessageHandlerRegistered = register;
		}

		void HandleScriptMessage(WebKit.UserContentManager sender, WebViewSignals.ScriptMessageArgs args)
		{
			using var signalArgs = args;
			// The JSCValue is only valid while its JavaScript context lives, so it is released here on
			// the GTK thread instead of by a finalizer that can run after navigation.
			using var value = args.Value;
			_webviewManager?.MessageReceivedInternal(AppOriginUri, value.ToString());
		}

		void HandleUriScheme(WebKit.URISchemeRequest request)
		{
			if (_webviewManager is null)
			{
				FinishWithError(request, 503, "Service Unavailable");
				return;
			}

			var uri = RemoveQueryAndFragment(request.GetUri());

			var allowFallbackOnHostPage = !Path.HasExtension(uri);

			if (!_webviewManager.TryGetResponseContentInternal(uri, allowFallbackOnHostPage, out var statusCode, out var statusMessage, out var content, out var headers))
			{
				content?.Dispose();
				FinishWithError(request, 404, "Not Found");
				return;
			}

			using var memory = new MemoryStream();
			using (content)
				content.CopyTo(memory);

			using var stream = CreateInputStream(memory.GetBuffer().AsSpan(0, (int)memory.Length));
			using var response = WebKit.URISchemeResponse.New(stream, memory.Length);
			response.SetContentType(headers.TryGetValue("Content-Type", out var contentType) ? contentType : "application/octet-stream");
			response.SetStatus((uint)statusCode, statusMessage);
			request.FinishWithResponse(response);
		}

		static void ReleaseOnMainLoop(WebKit.WebContext? webContext)
		{
			if (webContext is null)
				return;

			GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, () =>
			{
				webContext.Dispose();
				return false;
			});
		}

		internal static string RemoveQueryAndFragment(string uri)
		{
			var queryOrFragment = uri.IndexOfAny(['?', '#']);
			return queryOrFragment >= 0 ? uri.Substring(0, queryOrFragment) : uri;
		}

		static Gio.MemoryInputStream CreateInputStream(Span<byte> data)
		{
			// GLib.Bytes rejects empty buffers, so empty bodies use an empty stream.
			if (data.IsEmpty)
				return Gio.MemoryInputStream.New();

			using var bytes = GLib.Bytes.New(data);
			return Gio.MemoryInputStream.NewFromBytes(bytes);
		}

		static void FinishWithError(WebKit.URISchemeRequest request, uint statusCode, string statusText)
		{
			var body = Encoding.UTF8.GetBytes($"<html><body><h1>{statusCode} {statusText}</h1></body></html>");
			using var bytes = GLib.Bytes.New(body);
			using var stream = Gio.MemoryInputStream.NewFromBytes(bytes);
			using var response = WebKit.URISchemeResponse.New(stream, body.Length);
			response.SetContentType("text/html; charset=utf-8");
			response.SetStatus(statusCode, statusText);
			request.FinishWithResponse(response);
		}

		void StartWebViewCoreIfPossible()
		{
			if (!RequiredStartupPropertiesSet ||
				_webviewManager != null)
			{
				return;
			}
			if (PlatformView == null)
			{
				throw new InvalidOperationException($"Can't start {nameof(BlazorWebView)} without native web view instance.");
			}

			SetScriptMessageHandlerRegistration(register: true);

			// We assume the host page is always in the root of the content directory, because it's
			// unclear there's any other use case. We can add more options later if so.
			var contentRootDir = Path.GetDirectoryName(HostPage!) ?? string.Empty;
			var hostPageRelativePath = Path.GetRelativePath(contentRootDir, HostPage!);

			Logger.CreatingFileProvider(contentRootDir, hostPageRelativePath);

			var fileProvider = VirtualView.CreateFileProvider(contentRootDir);

			_webviewManager = new LinuxWebViewManager(
				PlatformView,
				Services!,
				new MauiDispatcher(Services!.GetRequiredService<IDispatcher>()),
				fileProvider,
				VirtualView.JSComponents,
				contentRootDir,
				hostPageRelativePath,
				Logger);

			_ = BlazorWebViewStaticContentHotReload.TryAttachToWebViewManager(_webviewManager);

			if (RootComponents != null)
			{
				foreach (var rootComponent in RootComponents)
				{
					Logger.AddingRootComponent(rootComponent.ComponentType?.FullName ?? string.Empty, rootComponent.Selector ?? string.Empty, rootComponent.Parameters?.Count ?? 0);

					// Since the page isn't loaded yet, this will always complete synchronously
					_ = rootComponent.AddToWebViewManagerAsync(_webviewManager);
				}
			}

			Logger.StartingInitialNavigation(VirtualView.StartPath);
			_webviewManager.Navigate(VirtualView.StartPath);
		}

		internal IFileProvider CreateFileProvider(string contentRootDir)
		{
			// Static web assets are copied next to the app as MauiAsset items, so they resolve
			// relative to the application base directory.
			var bundleRootDir = Path.Combine(AppContext.BaseDirectory, contentRootDir);
			return Directory.Exists(bundleRootDir)
				? new PhysicalFileProvider(bundleRootDir)
				: new NullFileProvider();
		}

		/// <summary>
		/// Calls the specified <paramref name="workItem"/> asynchronously and passes in the scoped services available to Razor components.
		/// </summary>
		/// <param name="workItem">The action to call.</param>
		/// <returns>Returns a <see cref="Task"/> representing <c>true</c> if the <paramref name="workItem"/> was called, or <c>false</c> if it was not called because Blazor is not currently running.</returns>
		/// <exception cref="ArgumentNullException">Thrown if <paramref name="workItem"/> is <c>null</c>.</exception>
		public virtual async Task<bool> TryDispatchAsync(Action<IServiceProvider> workItem)
		{
			ArgumentNullException.ThrowIfNull(workItem);
			if (_webviewManager is null)
			{
				return false;
			}

			return await _webviewManager.TryDispatchAsync(workItem);
		}
	}
}
