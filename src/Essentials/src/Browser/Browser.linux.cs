#nullable enable
using System;
using System.Threading.Tasks;

namespace Microsoft.Maui.ApplicationModel
{
	partial class BrowserImplementation : IBrowser
	{
		public Task<bool> OpenAsync(Uri uri, BrowserLaunchOptions options)
		{
			ArgumentNullException.ThrowIfNull(uri);

			return Task.FromResult(PlatformUtils.TryStartXdgOpen(uri.AbsoluteUri));
		}
	}
}
