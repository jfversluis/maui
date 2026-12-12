using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Platform;

namespace Microsoft.AspNetCore.Components.WebView.Maui
{
	/// <summary>
	/// An implementation of <see cref="WebViewManager"/> that renders web content in a WebKitGTK <see cref="WebKit.WebView"/>.
	/// </summary>
	internal class LinuxWebViewManager : WebViewManager
	{
		readonly WebKit.WebView _webview;
		readonly ILogger _logger;
		readonly string _contentRootRelativeToAppRoot;
		readonly Channel<string> _outgoing = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
		readonly Task _pump;

		public LinuxWebViewManager(WebKit.WebView webview, IServiceProvider provider, Dispatcher dispatcher, IFileProvider fileProvider, JSComponentConfigurationStore jsComponents, string contentRootRelativeToAppRoot, string hostPageRelativePath, ILogger logger)
			: base(provider, dispatcher, BlazorWebViewHandler.AppOriginUri, fileProvider, jsComponents, hostPageRelativePath)
		{
			ArgumentNullException.ThrowIfNull(webview);

			if (provider.GetService<MauiBlazorMarkerService>() is null)
			{
				throw new InvalidOperationException(
					"Unable to find the required services. " +
					$"Please add all the required services by calling '{nameof(IServiceCollection)}.{nameof(BlazorWebViewServiceCollectionExtensions.AddMauiBlazorWebView)}' in the application startup code.");
			}

			_webview = webview;
			_logger = logger;
			_contentRootRelativeToAppRoot = contentRootRelativeToAppRoot;
			_pump = PumpOutgoingMessagesAsync();
		}

		/// <inheritdoc />
		protected override void NavigateCore(Uri absoluteUri)
		{
			_logger.NavigatingToUri(absoluteUri);
			_webview.LoadUri(absoluteUri.ToString());
		}

		/// <inheritdoc />
		protected override void SendMessage(string message) =>
			_outgoing.Writer.TryWrite(message);

		/// <inheritdoc />
		protected override async ValueTask DisposeAsyncCore()
		{
			_outgoing.Writer.TryComplete();
			await base.DisposeAsyncCore();
			await _pump.ConfigureAwait(false);
		}

		// SendMessage can be called from the renderer's sync context on any thread, while WebKit
		// may only be touched on the GTK main loop, so messages are queued and evaluated in order there.
		async Task PumpOutgoingMessagesAsync()
		{
			await foreach (var message in _outgoing.Reader.ReadAllAsync().ConfigureAwait(false))
			{
				var script = $"__dispatchMessageCallback(\"{JavaScriptEncoder.Default.Encode(message)}\")";
				var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
				GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, () =>
				{
					_webview.RunJavaScriptAsync(script).ContinueWith(t =>
					{
						if (t.Exception is not null)
							_logger.LogDebug(t.Exception, "Failed to dispatch a Blazor message to the web view.");
						completion.TrySetResult();
					}, TaskScheduler.Default);
					return false;
				});
				await completion.Task.ConfigureAwait(false);
			}
		}

		internal bool TryGetResponseContentInternal(string uri, bool allowFallbackOnHostPage, out int statusCode, out string statusMessage, out Stream content, out IDictionary<string, string> headers)
		{
			var defaultResult = TryGetResponseContent(uri, allowFallbackOnHostPage, out statusCode, out statusMessage, out content, out headers);

			var hotReloadedResult = BlazorWebViewStaticContentHotReload.TryGetUpdatedStaticContent(
				_contentRootRelativeToAppRoot, uri, out var hotReloadedContent, out var hotReloadedContentType);
			if (hotReloadedResult)
			{
				statusCode = 200;
				content?.Dispose();
				content = hotReloadedContent!;
				if (hotReloadedContentType is not null)
				{
					headers["Content-Type"] = hotReloadedContentType;
				}
			}

			return defaultResult || hotReloadedResult;
		}

		internal void MessageReceivedInternal(Uri uri, string message) =>
			MessageReceived(uri, message);
	}
}
