using System;
using System.Threading.Tasks;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.Platform
{
	internal partial class ModalNavigationManager
	{
		WindowRootViewContainer? Container =>
			(_window.Handler?.PlatformView as Gtk.Window)?.GetChild() as WindowRootViewContainer;

		Task<Page> PopModalPlatformCoreAsync(bool animated)
		{
			var poppedPage = CurrentPlatformModalPage;
			_platformModalPages.Remove(poppedPage);

			Container?.PopModal();
			poppedPage.DisconnectHandlers();

			return Task.FromResult(poppedPage);
		}

		Task PushModalPlatformCoreAsync(Page modal, bool animated)
		{
			_ = modal ?? throw new ArgumentNullException(nameof(modal));
			var container = Container ??
				throw new InvalidOperationException("Root container not found");

			_platformModalPages.Add(modal);

			container.PushModal(modal.ToPlatform(WindowMauiContext));

			return Task.CompletedTask;
		}

		Task SyncModalStackWhenPlatformIsReadyCoreAsync() =>
			IsModalPlatformReadyCore ? SyncPlatformModalStackAsync() : Task.CompletedTask;

		bool IsModalPlatformReadyCore => Container is not null;
	}
}
