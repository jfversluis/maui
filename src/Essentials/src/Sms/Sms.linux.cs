using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Microsoft.Maui.ApplicationModel.Communication
{
	partial class SmsImplementation : ISms
	{
		readonly Lazy<bool> _hasHandler = new(() => PlatformUtils.HasMimeHandler("sms"));

		public bool IsComposeSupported => _hasHandler.Value;

		Task PlatformComposeAsync(SmsMessage message)
		{
			PlatformUtils.LaunchXdgOpen(BuildSmsUri(message));
			return Task.CompletedTask;
		}

		internal static string BuildSmsUri(SmsMessage message)
		{
			if (message is null)
				return "sms:";

			var recipients = (message.Recipients ?? Enumerable.Empty<string>())
				.Where(r => !string.IsNullOrWhiteSpace(r))
				.Select(r => PhoneNumberNormalizer.Normalize(r, nameof(message)))
				.Distinct(StringComparer.Ordinal);

			// RFC 5724: sms:<to>[,<to>...][?body=<text>]
			var uri = new StringBuilder("sms:").AppendJoin(',', recipients);
			if (!string.IsNullOrEmpty(message.Body))
				uri.Append("?body=").Append(Uri.EscapeDataString(message.Body));

			return uri.ToString();
		}
	}
}
