#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Microsoft.Maui
{
	public partial class StreamImageSourceService
	{
		public override Task<IImageSourceServiceResult<Gdk.Texture>?> GetTextureAsync(IImageSource imageSource, float scale = 1, CancellationToken cancellationToken = default) =>
			GetTextureAsync((IStreamImageSource)imageSource, scale, cancellationToken);

		public async Task<IImageSourceServiceResult<Gdk.Texture>?> GetTextureAsync(IStreamImageSource imageSource, float scale = 1, CancellationToken cancellationToken = default)
		{
			if (imageSource.IsEmpty)
				return null;

			try
			{
				using var stream = await imageSource.GetStreamAsync(cancellationToken)
					?? throw new InvalidOperationException("Unable to load image stream.");

				var texture = await TextureLoader.FromStreamAsync(stream, cancellationToken)
					?? throw new InvalidOperationException("Unable to decode image stream.");

				return new ImageSourceServiceResult(texture, texture.Dispose);
			}
			catch (Exception ex)
			{
				Logger?.LogWarning(ex, "Unable to load image stream.");
				throw;
			}
		}
	}
}
