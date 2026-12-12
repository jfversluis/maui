#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Maui.Storage;

namespace Microsoft.Maui.ApplicationModel.Communication
{
	partial class EmailImplementation : IEmail
	{
		const string TempFilePrefix = "mauimail-";
		const string CrLf = "\r\n";
		static readonly TimeSpan TempFileLifetime = TimeSpan.FromHours(1);
		static readonly TimeSpan StaleFileLifetime = TimeSpan.FromDays(1);

		const string EmlHandlerRequiredMessage =
			"HTML bodies and attachments require a default handler for message/rfc822 (.eml files). " +
			"Install a mail client that can open .eml files, such as Thunderbird, " +
			"and set it as the default for .eml files " +
			"(e.g. xdg-mime default org.mozilla.Thunderbird.desktop message/rfc822).";

		static readonly Lazy<bool> s_hasEmlHandler = new(() => PlatformUtils.HasMimeHandler(FileMimeTypes.EmailMessage));

		public bool IsComposeSupported => true;

		async Task PlatformComposeAsync(EmailMessage? message)
		{
			var needsEml = RequiresEml(message);
			if (needsEml && !s_hasEmlHandler.Value)
				throw new FeatureNotSupportedException(EmlHandlerRequiredMessage);

			if (!needsEml)
			{
				PlatformUtils.LaunchXdgOpen(message is null ? "mailto:" : ConvertToMailTo(message));
				return;
			}

			CleanupStaleEmlFiles();

			var path = await WriteTempEmlAsync(await ConvertToEmlAsync(message!));
			try
			{
				PlatformUtils.LaunchXdgOpen(path);
			}
			finally
			{
				_ = Task.Delay(TempFileLifetime).ContinueWith(_ => TryDelete(path), TaskScheduler.Default);
			}
		}

		internal static bool RequiresEml(EmailMessage? message) =>
			message is not null &&
			(message.BodyFormat != EmailBodyFormat.PlainText || message.Attachments?.Count > 0);

		internal static string ConvertToMailTo(EmailMessage message)
		{
			var query = new System.Collections.Generic.List<string>();

			if (!string.IsNullOrEmpty(message.Subject))
				query.Add("subject=" + Uri.EscapeDataString(message.Subject));
			if (!string.IsNullOrEmpty(message.Body))
				query.Add("body=" + Uri.EscapeDataString(message.Body));
			if (message.Cc?.Count > 0)
				query.Add("cc=" + Uri.EscapeDataString(string.Join(",", message.Cc)));
			if (message.Bcc?.Count > 0)
				query.Add("bcc=" + Uri.EscapeDataString(string.Join(",", message.Bcc)));

			var recipients = string.Join(",", message.To?.Select(Uri.EscapeDataString) ?? Enumerable.Empty<string>());
			var uri = $"mailto:{recipients}";
			if (query.Count > 0)
				uri += "?" + string.Join("&", query);

			return uri;
		}

		internal static async Task<string> ConvertToEmlAsync(EmailMessage message)
		{
			var builder = new StringBuilder();
			var boundary = $"----=_NextPart_{Guid.NewGuid():N}";
			var hasAttachments = message.Attachments?.Count > 0;
			var hasBody = !string.IsNullOrEmpty(message.Body);
			var bodyType = message.BodyFormat == EmailBodyFormat.Html ? "text/html" : "text/plain";

			// Strip CR/LF so user data can never inject extra headers
			static string Clean(string s) => s.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal);

			if (message.To?.Count > 0)
				AppendLine(builder, $"To: {Clean(string.Join(",", message.To))}");
			if (message.Cc?.Count > 0)
				AppendLine(builder, $"Cc: {Clean(string.Join(",", message.Cc))}");
			if (message.Bcc?.Count > 0)
				AppendLine(builder, $"Bcc: {Clean(string.Join(",", message.Bcc))}");
			if (!string.IsNullOrWhiteSpace(message.Subject))
				AppendLine(builder, $"Subject: {EncodeSubject(Clean(message.Subject))}");

			AppendLine(builder, $"Date: {DateTimeOffset.UtcNow.ToString("ddd, dd MMM yyyy HH:mm:ss '+0000'", CultureInfo.InvariantCulture)}");
			AppendLine(builder, "MIME-Version: 1.0");
			AppendLine(builder, "X-Unsent: 1");

			if (hasAttachments)
			{
				AppendLine(builder, $"Content-Type: multipart/mixed; boundary=\"{boundary}\"");
			}
			else
			{
				// Single-part message: all of its headers belong here, before the blank line
				AppendLine(builder, $"Content-Type: {bodyType}; charset=utf-8");
				if (hasBody)
					AppendLine(builder, "Content-Transfer-Encoding: quoted-printable");
			}

			AppendLine(builder);

			if (hasAttachments)
			{
				AppendLine(builder, "This is a multipart message in MIME format.");

				// Body part: always emitted, even when the body is empty (attachment-only messages)
				AppendLine(builder, $"--{boundary}");
				AppendLine(builder, $"Content-Type: {bodyType}; charset=utf-8");
				AppendLine(builder, "Content-Transfer-Encoding: quoted-printable");
				AppendLine(builder);
				AppendLine(builder, hasBody ? EncodeQuotedPrintable(message.Body!) : string.Empty);
				AppendLine(builder);

				foreach (var attachment in message.Attachments!)
					await AppendAttachmentAsync(builder, boundary, attachment);

				AppendLine(builder, $"--{boundary}--");
			}
			else if (hasBody)
			{
				AppendLine(builder, EncodeQuotedPrintable(message.Body!));
				AppendLine(builder);
			}

			return builder.ToString();
		}

		static StringBuilder AppendLine(StringBuilder builder, string value = "") =>
			builder.Append(value).Append(CrLf);

		static string EncodeQuotedPrintable(string value)
		{
			var bytes = Encoding.UTF8.GetBytes(value);
			var result = new StringBuilder();
			var lineLength = 0;

			for (var i = 0; i < bytes.Length; i++)
			{
				var b = bytes[i];

				// Normalize input newlines to CRLF without encoding them
				if (b == (byte)'\r' && i + 1 < bytes.Length && bytes[i + 1] == (byte)'\n')
				{
					result.Append(CrLf);
					lineLength = 0;
					i++;
					continue;
				}

				if (b == (byte)'\r' || b == (byte)'\n')
				{
					result.Append(CrLf);
					lineLength = 0;
					continue;
				}

				var atLineEnd = i + 1 == bytes.Length || bytes[i + 1] == (byte)'\r' || bytes[i + 1] == (byte)'\n';

				string token;
				if ((b >= 33 && b <= 60) || (b >= 62 && b <= 126))
					token = ((char)b).ToString();
				else if ((b == (byte)' ' || b == (byte)'\t') && !atLineEnd)
					token = ((char)b).ToString();
				else
					token = $"={b:X2}";

				// Leave room for the soft line break '='
				if (lineLength + token.Length > 75)
				{
					result.Append('=').Append(CrLf);
					lineLength = 0;
				}

				result.Append(token);
				lineLength += token.Length;
			}

			return result.ToString();
		}

		static async Task AppendAttachmentAsync(StringBuilder builder, string boundary, EmailAttachment attachment)
		{
			var contentType = string.IsNullOrWhiteSpace(attachment.ContentType)
				? FileMimeTypes.OctetStream
				: attachment.ContentType;

			await using var file = new FileStream(attachment.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);

			AppendLine(builder, $"--{boundary}");
			AppendLine(builder, $"Content-Type: {contentType}; {MimeParam("name", attachment.FileName)}");
			AppendLine(builder, "Content-Transfer-Encoding: base64");
			AppendLine(builder, $"Content-Disposition: attachment; {MimeParam("filename", attachment.FileName)}");
			AppendLine(builder);

			await using var base64Stream = new CryptoStream(file, new ToBase64Transform(), CryptoStreamMode.Read);
			var buffer = new byte[4096];
			var lineLength = 0;
			int bytesRead;

			while ((bytesRead = await base64Stream.ReadAsync(buffer)) > 0)
			{
				for (var i = 0; i < bytesRead; i++)
				{
					builder.Append((char)buffer[i]);
					if (++lineLength == 76)
					{
						AppendLine(builder);
						lineLength = 0;
					}
				}
			}

			if (lineLength > 0)
				AppendLine(builder);

			AppendLine(builder);
		}

		static string MimeParam(string name, string value)
		{
			value = value.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal);

			static string Quote(string s) => s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

			if (value.All(c => c is >= ' ' and < (char)0x7f))
				return $"{name}=\"{Quote(value)}\"";

			// Non-ASCII: RFC 2231 extended parameter only
			return $"{name}*=UTF-8''{Uri.EscapeDataString(value)}";
		}

		static string EncodeSubject(string subject)
		{
			if (subject.Any(c => c > 127))
				return $"=?utf-8?B?{Convert.ToBase64String(Encoding.UTF8.GetBytes(subject))}?=";

			return subject;
		}

		static async Task<string> WriteTempEmlAsync(string content)
		{
			var path = Path.Combine(FileSystem.CacheDirectory, $"{TempFilePrefix}{Guid.NewGuid():N}.eml");

			// Emails may contain private data: create the file readable by the current user only
			var options = new FileStreamOptions
			{
				Mode = FileMode.CreateNew,
				Access = FileAccess.Write,
				Share = FileShare.None,
				Options = FileOptions.Asynchronous,
				UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
			};

			await using var stream = new FileStream(path, options);
			await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
			await writer.WriteAsync(content);

			return path;
		}

		static void CleanupStaleEmlFiles()
		{
			try
			{
				var cutoff = DateTime.UtcNow - StaleFileLifetime;
				foreach (var path in Directory.EnumerateFiles(FileSystem.CacheDirectory, $"{TempFilePrefix}*.eml"))
				{
					if (File.GetLastWriteTimeUtc(path) < cutoff)
						TryDelete(path);
				}
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
			}
		}

		static void TryDelete(string path)
		{
			try
			{
				File.Delete(path);
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
			}
		}
	}
}
