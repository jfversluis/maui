#nullable enable
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Accessibility
{
	partial class SemanticScreenReaderImplementation : ISemanticScreenReader
	{
		public void Announce(string text)
		{
			if (string.IsNullOrWhiteSpace(text))
				return;

			if (PlatformUtils.IsMainThread)
				AnnounceCore(text);
			else
				PlatformUtils.BeginInvokeOnMainThread(() => AnnounceCore(text));
		}

		static void AnnounceCore(string text) =>
			PlatformUtils.GetActiveWindow()?.Announce(text, Gtk.AccessibleAnnouncementPriority.Medium);
	}
}
