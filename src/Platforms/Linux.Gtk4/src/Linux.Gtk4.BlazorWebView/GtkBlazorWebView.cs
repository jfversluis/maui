using System.Reflection;
using System.Collections.Specialized;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Platforms.Linux.Gtk4.Platform;
using WebKit;
using WebView = WebKit.WebView;

namespace Microsoft.Maui.Platforms.Linux.Gtk4.BlazorWebView;

/// <summary>
/// WebKitGTK WebView wrapper for Blazor Hybrid on Linux.
/// Registers custom app:// URI scheme and handles JS interop.
/// Based on the DevToys.Linux BlazorWebView implementation.
/// </summary>
public sealed class GtkBlazorWebView : IDisposable
{
	const string InteropName = "mauilinuxinterop";
	const string Scheme = "app";
	internal const string AppHostAddress = "localhost";
	internal static readonly Uri AppOriginUri = new($"{Scheme}://{AppHostAddress}/");

	const string BlazorInitScript =
		$$"""
		window.__receiveMessageCallbacks = [];
		window.__dispatchMessageCallback = function(message) {
			window.__receiveMessageCallbacks.forEach(
				function(callback) {
					try { callback(message); } catch { }
				});
		};
		window.external = {
			sendMessage: function(message) {
				window.webkit.messageHandlers.{{InteropName}}.postMessage(message);
			},
			receiveMessage: function(callback) {
				window.__receiveMessageCallbacks.push(callback);
			}
		};
		try { Blazor.start(); } catch {}
		(function () {
			window.onpageshow = function(event) {
				if (event.persisted) { window.location.reload(); }
			};
		})();
		""";

	readonly IServiceProvider _serviceProvider;
	readonly WebContext _webContext;
	GtkWebViewManager? _webViewManager;
	UserContentManager? _userContentManager;
	readonly Microsoft.Maui.Platforms.Shared.RootComponentReconciler<RootComponent> _rootComponentReconciler = new();
	RootComponent[] _desiredRootComponents = [];
	bool _disposed;
	string? _hostPage;
	static int _moduleInitialized;

	/// <summary>
	/// Ensures WebKitGTK native libraries are properly resolved.
	/// Call this early in Program.Main before any WebKit types are used.
	/// </summary>
	public static void InitializeWebKit()
	{
		if (Interlocked.Exchange(ref _moduleInitialized, 1) != 0)
			return;

		// Fail fast with a friendly message if GTK is missing or too old, before any
		// GirCore GTK/WebKit native initialization happens below.
		GtkRuntime.EnsureSupported();

		// Register GirCore DLL import resolver so "WebKit" maps to libwebkitgtk-6.0.so
		WebKit.Module.Initialize();
	}

	public GtkBlazorWebView(IServiceProvider serviceProvider)
	{
		InitializeWebKit();
		_serviceProvider = serviceProvider;
		_webContext = WebContext.New();
		WebKitWebView = CreateWebView();
		RootComponents = new RootComponentsCollection();
		RootComponents.CollectionChanged += OnRootComponentsCollectionChanged;
	}

	internal WebView WebKitWebView { get; }

	/// <summary>
	/// Gets the GTK widget for embedding in the UI tree.
	/// </summary>
	public Gtk.Widget Widget => WebKitWebView;

	public string? HostPage
	{
		get => _hostPage;
		set
		{
			_hostPage = value;
			StartWebViewCoreIfPossible();
		}
	}

	public string StartPath { get; set; } = "/";

	public RootComponentsCollection RootComponents { get; }

	public void Dispose()
	{
		if (_disposed)
			return;
		_disposed = true;
		RootComponents.CollectionChanged -= OnRootComponentsCollectionChanged;

		if (_userContentManager != null)
		{
			// The detailed signal connection is independent of the registered JS
			// message handler and must be disconnected before releasing its owner.
			GtkWebViewSignals.ScriptMessageReceived.Disconnect(_userContentManager, HandleScriptMessage);
			_userContentManager.UnregisterScriptMessageHandler(InteropName, null);
			_userContentManager = null;
		}

		if (_webViewManager != null)
		{
			var manager = _webViewManager;
			_webViewManager = null;
			// Do not release the native context while managed teardown is still using it.
			if (!Task.Run(async () => await manager.DisposeAsync()).Wait(TimeSpan.FromSeconds(5)))
				throw new TimeoutException("Blazor WebView teardown did not complete before the native context could be released.");
		}
		WebKitWebView.Dispose();
		_webContext.Dispose();
	}

	WebView CreateWebView()
	{
		using var contextArgument = new GObject.ConstructArgument("web-context", new GObject.Value(_webContext));
		var webView = WebView.NewWithProperties([contextArgument]);

		// Make web view transparent for Blazor styling
		webView.SetBackgroundColor(new Gdk.RGBA { Red = 0, Blue = 0, Green = 0, Alpha = 0 });

		// Configure settings
		var settings = webView.GetSettings();
		settings.JavascriptCanAccessClipboard = true;
		settings.EnableBackForwardNavigationGestures = false;
		webView.SetSettings(settings);

		// Handle JS→.NET messages
		_userContentManager = webView.GetUserContentManager();
		GtkWebViewSignals.ScriptMessageReceived.Connect(
			_userContentManager,
			HandleScriptMessage,
			after: false,
			detail: InteropName);
		_userContentManager.RegisterScriptMessageHandler(InteropName, null);

		// Inject Blazor initialization script
		_userContentManager.AddScript(
			UserScript.New(
				BlazorInitScript,
				injectedFrames: UserContentInjectedFrames.AllFrames,
				injectionTime: UserScriptInjectionTime.End,
				allowList: null,
				blockList: null));

		// Register app:// scheme for Blazor static content
		// The default context outlives the managed runtime and retains scheme callbacks.
		// Own the context so callbacks are released with this view, before runtime shutdown.
		_webContext.RegisterUriScheme(Scheme, HandleUriScheme);

		return webView;
	}

	void HandleScriptMessage(
		UserContentManager ucm,
		GtkWebViewSignals.ScriptMessageArgs args)
	{
		using var signalArgs = args;
		// The message JSCValue is only valid while its JavaScript context lives. Release GirCore's
		// wrapper here, on the GTK thread, instead of leaving it to a finalizer whose queued
		// toggle-ref removal can run after navigation has destroyed that context.
		using var result = args.Value;
		_webViewManager?.MessageReceivedInternal(AppOriginUri, result.ToString());
	}

	void HandleUriScheme(URISchemeRequest request)
	{
		if (request.GetScheme() != Scheme)
		{
			FinishUriSchemeRequest(request, 400, "Bad Request", "Unsupported URI scheme.");
			return;
		}

		if (_webViewManager == null)
		{
			FinishUriSchemeRequest(request, 503, "Service Unavailable", "Blazor WebView is not ready yet.");
			return;
		}

		string uri = UriHelpers.RemoveQueryAndFragment(request.GetUri());
		bool allowFallbackOnHostPage = !System.IO.Path.HasExtension(uri);

		if (_webViewManager.TryGetResponseContentInternal(
			uri,
			allowFallbackOnHostPage,
			out int statusCode,
			out string statusMessage,
			out Stream content,
			out IDictionary<string, string> headers))
		{
			using var ms = new MemoryStream();
			content.CopyTo(ms);
			content.Dispose();

			var contentType = headers.TryGetValue("Content-Type", out var ct) ? ct : "application/octet-stream";
			using var bytes = GLib.Bytes.New(ms.GetBuffer().AsSpan(0, (int)ms.Length));
			using var inputStream = Gio.MemoryInputStream.NewFromBytes(bytes);

			using var response = URISchemeResponse.New(inputStream, ms.Length);
			response.SetContentType(contentType);
			response.SetStatus((uint)statusCode, statusMessage);
			request.FinishWithResponse(response);
			return;
		}

		FinishUriSchemeRequest(request, 404, "Not Found", $"No Blazor content was found for '{uri}'.");
	}

	void StartWebViewCoreIfPossible()
	{
		if (HostPage == null || _webViewManager != null)
			return;

		string contentRootDir = System.IO.Path.GetDirectoryName(HostPage!) ?? string.Empty;
		string hostPageRelativePath = System.IO.Path.GetRelativePath(contentRootDir, HostPage!);

		var fileProvider = CreateFileProvider(contentRootDir);

		_webViewManager = new GtkWebViewManager(
			AppOriginUri,
			this,
			_serviceProvider,
			fileProvider,
			RootComponents.JSComponents,
			contentRootDir,
			hostPageRelativePath);

		SynchronizeRootComponents(navigate: true);
	}

	void OnRootComponentsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
		=> SynchronizeRootComponents();

	internal void SetRootComponents(IEnumerable<RootComponent> components)
	{
		RootComponents.CollectionChanged -= OnRootComponentsCollectionChanged;
		try
		{
			RootComponents.Clear();
			foreach (var component in components)
				RootComponents.Add(component);
		}
		finally
		{
			RootComponents.CollectionChanged += OnRootComponentsCollectionChanged;
		}
		SynchronizeRootComponents();
	}

	async void SynchronizeRootComponents(bool navigate = false)
	{
		var manager = _webViewManager;
		if (manager == null || _disposed)
			return;

		Volatile.Write(ref _desiredRootComponents, RootComponents.ToArray());
		try
		{
			await manager.Dispatcher.InvokeAsync(async () =>
			{
				await _rootComponentReconciler.SynchronizeAsync(
					() => _disposed ? [] : Volatile.Read(ref _desiredRootComponents),
					item => item.AddToWebViewManagerAsync(manager),
					item => item.RemoveFromWebViewManagerAsync(manager));
				if (navigate && !_disposed)
					manager.Navigate(StartPath);
			});
		}
		catch (Exception ex)
		{
			_serviceProvider.GetService<ILogger<GtkBlazorWebView>>()?
				.LogError(ex, "GTK Blazor root component synchronization failed.");
			System.Diagnostics.Trace.TraceError($"GTK Blazor root component synchronization failed: {ex}");
		}
	}

	internal static IFileProvider CreateFileProvider(string contentRootDir)
	{
		string contentRoot = System.IO.Path.GetDirectoryName(Assembly.GetEntryAssembly()!.Location)!;
		string bundleRootDir = System.IO.Path.Combine(contentRoot, contentRootDir);

		if (Directory.Exists(bundleRootDir))
			return new PhysicalFileProvider(bundleRootDir);

		return new NullFileProvider();
	}

#if NET11_0_OR_GREATER
	internal Task<bool> TryDispatchAsync(Action<IServiceProvider> workItem)
	{
		ArgumentNullException.ThrowIfNull(workItem);
		return _webViewManager?.TryDispatchAsync(workItem) ?? Task.FromResult(false);
	}
#endif

	static void FinishUriSchemeRequest(URISchemeRequest request, uint statusCode, string statusText, string message)
	{
		var body = Encoding.UTF8.GetBytes($"<html><body><h1>{statusCode} {statusText}</h1><p>{message}</p></body></html>");
		using var bytes = GLib.Bytes.New(body);
		using var stream = Gio.MemoryInputStream.NewFromBytes(bytes);
		using var response = URISchemeResponse.New(stream, body.Length);
		response.SetContentType("text/html; charset=utf-8");
		response.SetStatus(statusCode, statusText);
		request.FinishWithResponse(response);
	}
}
