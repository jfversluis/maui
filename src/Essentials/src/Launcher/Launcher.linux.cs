#nullable enable
using System;
using System.Threading.Tasks;

namespace Microsoft.Maui.ApplicationModel
{
	partial class LauncherImplementation
	{
		Task<bool> PlatformCanOpenAsync(Uri uri)
		{
			if (uri.IsFile || uri.Scheme is "http" or "https")
				return Task.FromResult(true);

			return Task.FromResult(PlatformUtils.HasMimeHandler($"x-scheme-handler/{uri.Scheme}"));
		}

		Task<bool> PlatformOpenAsync(Uri uri) =>
			Task.FromResult(PlatformUtils.TryStartXdgOpen(uri.AbsoluteUri));

		Task<bool> PlatformOpenAsync(OpenFileRequest request)
		{
			if (request.File is null)
				return Task.FromResult(false);

			return Task.FromResult(PlatformUtils.TryStartXdgOpen(request.File.FullPath));
		}

		async Task<bool> PlatformTryOpenAsync(Uri uri)
		{
			if (!await PlatformCanOpenAsync(uri))
				return false;

			return await PlatformOpenAsync(uri);
		}
	}
}
