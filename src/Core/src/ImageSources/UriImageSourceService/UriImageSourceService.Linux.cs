#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Microsoft.Maui
{
	public partial class UriImageSourceService
	{
		public override Task<IImageSourceServiceResult<Gdk.Texture>?> GetTextureAsync(IImageSource imageSource, float scale = 1, CancellationToken cancellationToken = default) =>
			GetTextureAsync((IUriImageSource)imageSource, scale, cancellationToken);

		public async Task<IImageSourceServiceResult<Gdk.Texture>?> GetTextureAsync(IUriImageSource imageSource, float scale = 1, CancellationToken cancellationToken = default)
		{
			if (imageSource.IsEmpty)
				return null;

			if (!UriImageLoader.CanLoad(imageSource))
				throw new InvalidOperationException("Unable to load URI as a stream.");

			// Read on the calling thread: the image source may be a bindable object.
			var uri = imageSource.Uri;

			try
			{
				var cachingEnabled = imageSource.CachingEnabled;
				var cacheValidity = imageSource.CacheValidity;
				var fetch = UriImageLoader.GetCustomFetch(imageSource);
				var bytes = await UriImageLoader.RunLoadAsync(
					imageSource,
					token => Loader.LoadAsync(uri, cachingEnabled, cacheValidity, fetch, token),
					cancellationToken);

				cancellationToken.ThrowIfCancellationRequested();

				Gdk.Texture texture;
				try
				{
					texture = TextureLoader.FromBytes(bytes);
				}
				catch (Exception) when (!cancellationToken.IsCancellationRequested)
				{
					// The data could not be decoded: do not keep it in the cache.
					Loader.Invalidate(uri, bytes);
					throw;
				}

				return new ImageSourceServiceResult(texture, texture.Dispose);
			}
			catch (Exception ex)
			{
				Logger?.LogWarning(ex, "Unable to load image from URI '{Uri}'.", uri);
				throw;
			}
		}
	}
}
