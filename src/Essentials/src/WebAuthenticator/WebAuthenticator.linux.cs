#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Authentication
{
	// Opens the system browser and receives the callback on a loopback HTTP listener (RFC 8252).
	partial class WebAuthenticatorImplementation : IWebAuthenticator
	{
		static readonly TimeSpan AuthenticationTimeout = TimeSpan.FromMinutes(5);

		public Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions webAuthenticatorOptions)
			=> AuthenticateAsync(webAuthenticatorOptions, CancellationToken.None);

		public async Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions webAuthenticatorOptions, CancellationToken cancellationToken)
		{
			ArgumentNullException.ThrowIfNull(webAuthenticatorOptions);

			var url = webAuthenticatorOptions.Url
				?? throw new ArgumentException("Url is required.", nameof(webAuthenticatorOptions));
			var callbackUrl = webAuthenticatorOptions.CallbackUrl
				?? throw new ArgumentException("CallbackUrl is required.", nameof(webAuthenticatorOptions));

			if (!string.Equals(callbackUrl.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) || !callbackUrl.IsLoopback)
				throw new FeatureNotSupportedException("WebAuthenticator on Linux requires a loopback HTTP callback URL (for example, http://127.0.0.1/callback).");

			using var listener = CreateLoopbackListener(callbackUrl, out var redirectUri);

			// When the callback URL has no explicit port an ephemeral one is bound, so the
			// redirect_uri sent to the identity provider must match the actual listener.
			if (redirectUri != callbackUrl)
				url = ReplaceQueryParameter(url, "redirect_uri", redirectUri.AbsoluteUri);

			cancellationToken.ThrowIfCancellationRequested();

			var authUrl = url.AbsoluteUri;
			await Task.Run(() => PlatformUtils.LaunchXdgOpen(authUrl), cancellationToken).ConfigureAwait(false);

			using var timeout = PlatformUtils.LinkWithTimeout(cancellationToken, AuthenticationTimeout);

			while (true)
			{
				using var client = await listener.AcceptTcpClientAsync(timeout.Token).ConfigureAwait(false);

				var responseUri = await TryHandleCallbackAsync(client, redirectUri, timeout.Token).ConfigureAwait(false);
				if (responseUri is not null)
					return new WebAuthenticatorResult(responseUri, webAuthenticatorOptions.ResponseDecoder);
			}
		}

		static TcpListener CreateLoopbackListener(Uri callbackUrl, out Uri redirectUri)
		{
			var port = callbackUrl.IsDefaultPort ? 0 : callbackUrl.Port;
			var address = IPAddress.TryParse(callbackUrl.DnsSafeHost, out var parsed) ? parsed : IPAddress.Loopback;

			var listener = new TcpListener(address, port);
			listener.Start();

			var endpoint = (IPEndPoint)listener.LocalEndpoint;
			redirectUri = new UriBuilder(callbackUrl)
			{
				Port = endpoint.Port,
				Fragment = string.Empty,
			}.Uri;

			return listener;
		}

		static Uri ReplaceQueryParameter(Uri uri, string name, string value)
		{
			var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
			if (!string.IsNullOrEmpty(uri.Query))
				WebUtils.UnpackParameters(uri.Query.AsSpan(1), parameters);

			parameters[name] = value;

			var query = new StringBuilder();
			foreach (var pair in parameters)
			{
				if (query.Length > 0)
					query.Append('&');

				query.Append(Uri.EscapeDataString(pair.Key)).Append('=').Append(Uri.EscapeDataString(pair.Value));
			}

			return new UriBuilder(uri) { Query = query.ToString() }.Uri;
		}

		static async Task<Uri?> TryHandleCallbackAsync(TcpClient client, Uri redirectUri, CancellationToken cancellationToken)
		{
			using var stream = client.GetStream();
			using var reader = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);

			var requestLine = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
			if (string.IsNullOrWhiteSpace(requestLine))
			{
				await WriteResponseAsync(stream, HttpStatusCode.BadRequest, "Invalid authentication callback.", cancellationToken).ConfigureAwait(false);
				return null;
			}

			string? header;
			do
			{
				header = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
			}
			while (!string.IsNullOrEmpty(header));

			var parts = requestLine.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length < 2 || !string.Equals(parts[0], "GET", StringComparison.OrdinalIgnoreCase))
			{
				await WriteResponseAsync(stream, HttpStatusCode.MethodNotAllowed, "Only GET callbacks are supported.", cancellationToken).ConfigureAwait(false);
				return null;
			}

			if (!Uri.TryCreate(redirectUri, parts[1], out var responseUri))
			{
				await WriteResponseAsync(stream, HttpStatusCode.BadRequest, "Invalid authentication callback.", cancellationToken).ConfigureAwait(false);
				return null;
			}

			if (!string.Equals(responseUri.AbsolutePath, redirectUri.AbsolutePath, StringComparison.Ordinal))
			{
				await WriteResponseAsync(stream, HttpStatusCode.NotFound, "Waiting for the configured authentication callback.", cancellationToken).ConfigureAwait(false);
				return null;
			}

			await WriteResponseAsync(stream, HttpStatusCode.OK, "You can close this window.", cancellationToken).ConfigureAwait(false);
			return responseUri;
		}

		static async Task WriteResponseAsync(Stream stream, HttpStatusCode statusCode, string message, CancellationToken cancellationToken)
		{
			var title = statusCode == HttpStatusCode.OK ? "Authentication complete" : $"{(int)statusCode} {statusCode}";
			var body = $"<html><body><h1>{WebUtility.HtmlEncode(title)}</h1><p>{WebUtility.HtmlEncode(message)}</p></body></html>";
			var response = $"HTTP/1.1 {(int)statusCode} {statusCode}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}";

			await stream.WriteAsync(Encoding.UTF8.GetBytes(response), cancellationToken).ConfigureAwait(false);
			await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
		}
	}
}
