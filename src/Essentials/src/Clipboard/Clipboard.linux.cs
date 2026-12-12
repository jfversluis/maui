#nullable enable
using System.Threading.Tasks;

namespace Microsoft.Maui.ApplicationModel.DataTransfer
{
	partial class ClipboardImplementation : IClipboard
	{
		const string TextMimeType = "text/plain";

		Gdk.Clipboard? _listeningClipboard;

		public Task SetTextAsync(string? text) =>
			PlatformUtils.InvokeOnMainThreadAsync(() =>
			{
				var clipboard = GetClipboard();
				if (clipboard is null)
					return false;

				if (text is null)
					clipboard.SetContent(null);
				else
					clipboard.SetText(text);

				return true;
			});

		public bool HasText
		{
			get
			{
				try
				{
					return GetClipboard()?.GetFormats().ContainMimeType(TextMimeType) ?? false;
				}
				catch
				{
					return false;
				}
			}
		}

		public Task<string?> GetTextAsync() =>
			PlatformUtils.InvokeOnMainThreadAsync(async () =>
			{
				var clipboard = GetClipboard();
				if (clipboard is null)
					return null;

				try
				{
					return await clipboard.ReadTextAsync();
				}
				catch
				{
					return null;
				}
			});

		void StartClipboardListeners()
		{
			_listeningClipboard = GetClipboard();
			if (_listeningClipboard is not null)
				_listeningClipboard.OnChanged += OnGdkClipboardChanged;
		}

		void StopClipboardListeners()
		{
			if (_listeningClipboard is not null)
				_listeningClipboard.OnChanged -= OnGdkClipboardChanged;

			_listeningClipboard = null;
		}

		void OnGdkClipboardChanged(Gdk.Clipboard sender, System.EventArgs args) =>
			OnClipboardContentChanged();

		static Gdk.Clipboard? GetClipboard() =>
			Gdk.Display.GetDefault()?.GetClipboard();
	}
}
