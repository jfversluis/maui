#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Microsoft.Maui
{
	public partial class FileImageSourceService
	{
		public override Task<IImageSourceServiceResult<Gdk.Texture>?> GetTextureAsync(IImageSource imageSource, float scale = 1, CancellationToken cancellationToken = default) =>
			GetTextureAsync((IFileImageSource)imageSource, scale, cancellationToken);

		public Task<IImageSourceServiceResult<Gdk.Texture>?> GetTextureAsync(IFileImageSource imageSource, float scale = 1, CancellationToken cancellationToken = default)
		{
			if (imageSource.IsEmpty)
				return Task.FromResult<IImageSourceServiceResult<Gdk.Texture>?>(null);

			var filename = imageSource.File;
			try
			{
				cancellationToken.ThrowIfCancellationRequested();

				var path = TextureLoader.ResolveFilePath(filename)
					?? throw new InvalidOperationException("Unable to load image file.");
				var texture = Gdk.Texture.NewFromFilename(path);

				return Task.FromResult<IImageSourceServiceResult<Gdk.Texture>?>(new ImageSourceServiceResult(texture, texture.Dispose));
			}
			catch (Exception ex)
			{
				Logger?.LogWarning(ex, "Unable to load image file '{File}'.", filename);
				throw;
			}
		}
	}
}
