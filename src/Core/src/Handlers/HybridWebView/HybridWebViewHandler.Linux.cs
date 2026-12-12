using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Platform;
using Microsoft.Maui.Storage;

namespace Microsoft.Maui.Handlers
{
	// TODO: Linux parity gaps: WebViewInitializationStarted/Completed and WebResourceRequested
	// are not raised (their event args have no Linux payload yet), and FlowDirection is not mapped.
	public partial class HybridWebViewHandler : ViewHandler<IHybridWebView, WebKit.WebView>
	{
		static readonly Dictionary<IntPtr, WeakReference<HybridWebViewHandler>> s_handlers = new();
		static bool s_schemeRegistered;

		protected override WebKit.WebView CreatePlatformView()
		{
			WebViewHandler.EnsureWebKitInitialized();
			EnsureSchemeRegistered();

			var webView = WebKit.WebView.New();
			var settings = webView.GetSettings();
			settings.SetEnableJavascript(true);
			if (DeveloperTools.Enabled)
				settings.SetEnableDeveloperExtras(true);

			webView.SetHexpand(true);
			webView.SetVexpand(true);
			return webView;
		}

		protected override void ConnectHandler(WebKit.WebView platformView)
		{
			base.ConnectHandler(platformView);
			s_handlers[platformView.Handle.DangerousGetHandle()] = new WeakReference<HybridWebViewHandler>(this);
			platformView.LoadUri(AppOrigin);
		}

		protected override void DisconnectHandler(WebKit.WebView platformView)
		{
			s_handlers.Remove(platformView.Handle.DangerousGetHandle());
			base.DisconnectHandler(platformView);
		}

		internal static void EvaluateJavaScript(IHybridWebViewHandler handler, IHybridWebView hybridWebView, EvaluateJavaScriptAsyncRequest request)
		{
			if (handler.PlatformView is not { } platformView)
			{
				request.TrySetCanceled();
				return;
			}

			request.RunAndReport(EvaluateToStringAsync(platformView, request.Script));
		}

		static async Task<string> EvaluateToStringAsync(WebKit.WebView platformView, string script) =>
			await platformView.EvaluateJavaScriptToStringAsync(script) ?? string.Empty;

		public static void MapSendRawMessage(IHybridWebViewHandler handler, IHybridWebView hybridWebView, object? arg)
		{
			if (arg is not HybridWebViewRawMessage rawMessage || handler.PlatformView is not { } platformView || handler is not HybridWebViewHandler platformHandler)
				return;

			// HybridWebView.js listens for window 'message' events whose source is null when
			// no WebKit message handler is registered, which is the transport used here.
			var payload = JsonSerializer.Serialize(rawMessage.Message ?? string.Empty, RawMessageJsonContext.Default.String);
			_ = platformHandler.RunScriptAsync(platformView, $"window.dispatchEvent(new MessageEvent('message', {{ data: {payload} }}));");
		}

		async Task RunScriptAsync(WebKit.WebView platformView, string script)
		{
			try
			{
				await platformView.RunJavaScriptAsync(script);
			}
			catch (Exception ex)
			{
				MauiContext?.CreateLogger<HybridWebViewHandler>()?.LogWarning(ex, "Failed to send a raw message to the HybridWebView");
			}
		}

		static void EnsureSchemeRegistered()
		{
			if (s_schemeRegistered)
				return;

			s_schemeRegistered = true;
			var context = WebKit.WebContext.GetDefault();
			var security = context.GetSecurityManager();
			security.RegisterUriSchemeAsSecure(AppHostScheme);
			security.RegisterUriSchemeAsCorsEnabled(AppHostScheme);
			context.RegisterUriScheme(AppHostScheme, OnSchemeRequest);
		}

		static void OnSchemeRequest(WebKit.URISchemeRequest request)
		{
			var webView = request.GetWebView();
			if (!s_handlers.TryGetValue(webView.Handle.DangerousGetHandle(), out var reference) || !reference.TryGetTarget(out var handler))
			{
				Finish(request, null, null, 404, "Not Found");
				return;
			}

			handler.HandleSchemeRequest(request);
		}

		async void HandleSchemeRequest(WebKit.URISchemeRequest request)
		{
			var logger = MauiContext?.CreateLogger<HybridWebViewHandler>();
			try
			{
				var (content, contentType, statusCode, reason) = await GetResponseAsync(request, logger);
				Finish(request, content, contentType, statusCode, reason);
			}
			catch (Exception ex)
			{
				logger?.LogError(ex, "Failed to handle the HybridWebView request for {Url}", request.GetUri());
				Finish(request, null, null, 500, "Internal Server Error");
			}
		}

		async Task<(byte[]? Content, string? ContentType, int StatusCode, string Reason)> GetResponseAsync(WebKit.URISchemeRequest request, ILogger? logger)
		{
			var url = request.GetUri();
			var requestUri = WebUtils.RemovePossibleQueryString(url);

			if (!Uri.TryCreate(requestUri, UriKind.Absolute, out var uri) || !AppOriginUri.IsBaseOf(uri))
				return (null, null, 404, "Not Found");

			var relativePath = WebUtils.ResolveRelativePath(AppOriginUri, uri);
			if (relativePath is null)
			{
				logger?.LogDebug("Request for {Url} resolved to an invalid path.", url);
				return (null, null, 404, "Not Found");
			}

			if (relativePath == HybridWebViewDotJsPath)
			{
				using var jsStream = GetEmbeddedStream(HybridWebViewDotJsPath);
				if (jsStream is not null)
					return (await ReadAllAsync(jsStream), "application/javascript", 200, "OK");
			}

			if (relativePath == InvokeDotNetPath || relativePath == SendMessagePath)
			{
				var headers = GetHeaders(request);
				if (!HasExpectedHeaders(headers))
				{
					logger?.LogError("{Endpoint} endpoint missing or invalid request header", relativePath);
					return (null, null, 400, "Bad Request");
				}

				if (!string.Equals(request.GetHttpMethod(), "POST", StringComparison.OrdinalIgnoreCase))
				{
					logger?.LogError("{Endpoint} endpoint only accepts POST requests. Received: {Method}", relativePath, request.GetHttpMethod());
					return (null, null, 405, "Method Not Allowed");
				}

				var body = ReadBody(request);
				if (string.IsNullOrEmpty(body))
				{
					foreach (var header in headers)
					{
						if (string.Equals(header.Key, InvokeDotNetBodyHeaderName, StringComparison.OrdinalIgnoreCase))
							body = header.Value;
					}
				}

				if (string.IsNullOrEmpty(body))
				{
					logger?.LogError("{Endpoint} request has no body", relativePath);
					return (null, null, 400, "Bad Request");
				}

				if (relativePath == SendMessagePath)
				{
					MessageReceived(body);
					return (null, null, 204, "No Content");
				}

				var contentBytes = await InvokeDotNetAsync(stringBody: body);
				if (contentBytes is not null)
					return (contentBytes, "application/json", 200, "OK");
			}

			string contentType;
			if (string.IsNullOrEmpty(relativePath))
			{
				relativePath = VirtualView.DefaultFile;
				contentType = "text/html";
			}
			else if (!ContentTypeProvider.TryGetContentType(relativePath, out contentType!))
			{
				contentType = "text/plain";
				logger?.LogWarning("Could not determine content type for '{relativePath}'", relativePath);
			}

			var assetPath = FileSystemUtils.Combine(VirtualView.HybridRoot!, relativePath!);
			using var contentStream = assetPath is not null ? await GetAssetStreamAsync(assetPath) : null;
			if (contentStream is not null)
				return (await ReadAllAsync(contentStream), contentType, 200, "OK");

			logger?.LogDebug("Request for {Url} could not be fulfilled.", url);
			return (null, null, 404, "Not Found");
		}

		static readonly string[] BridgeHeaderNames = [InvokeDotNetTokenHeaderName, InvokeDotNetBodyHeaderName, "Origin", "Referer"];

		static List<KeyValuePair<string, string>> GetHeaders(WebKit.URISchemeRequest request)
		{
			// Soup.MessageHeaders.Foreach cannot be marshaled by GirCore, so read only the headers the bridge uses.
			var headers = new List<KeyValuePair<string, string>>();
			var httpHeaders = request.GetHttpHeaders();
			if (httpHeaders is null)
				return headers;

			foreach (var name in BridgeHeaderNames)
			{
				if (httpHeaders.GetOne(name) is { } value)
					headers.Add(new KeyValuePair<string, string>(name, value));
			}

			return headers;
		}

		static string? ReadBody(WebKit.URISchemeRequest request)
		{
			var stream = request.GetHttpBody();
			if (stream is null)
				return null;

			using var buffer = new MemoryStream();
			var chunk = new byte[4096];
			while (true)
			{
				var read = (int)stream.Read(chunk, null);
				if (read <= 0)
					break;
				buffer.Write(chunk, 0, read);
			}

			return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
		}

		static async Task<byte[]> ReadAllAsync(Stream stream)
		{
			using var buffer = new MemoryStream();
			await stream.CopyToAsync(buffer);
			return buffer.ToArray();
		}

		static void Finish(WebKit.URISchemeRequest request, byte[]? content, string? contentType, int statusCode, string reason)
		{
			// Requests must be completed on the GTK thread; continuations may resume elsewhere.
			GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, () =>
			{
				FinishCore(request, content, contentType, statusCode, reason);
				return false;
			});
		}

		static void FinishCore(WebKit.URISchemeRequest request, byte[]? content, string? contentType, int statusCode, string reason)
		{
			content ??= Array.Empty<byte>();
			// GLib.Bytes rejects empty buffers, so empty bodies use an empty stream.
			Gio.MemoryInputStream stream;
			if (content.Length == 0)
			{
				stream = Gio.MemoryInputStream.New();
			}
			else
			{
				using var bytes = GLib.Bytes.New(content);
				stream = Gio.MemoryInputStream.NewFromBytes(bytes);
			}
			var response = WebKit.URISchemeResponse.New(stream, content.Length);
			response.SetStatus((uint)statusCode, reason);
			if (contentType is not null)
				response.SetContentType(contentType);
			request.FinishWithResponse(response);
		}

		[JsonSerializable(typeof(string))]
		partial class RawMessageJsonContext : JsonSerializerContext
		{
		}
	}
}
