#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Microsoft.Maui
{
	public partial class FontImageSourceService
	{
		public override Task<IImageSourceServiceResult<Gdk.Texture>?> GetTextureAsync(IImageSource imageSource, float scale = 1, CancellationToken cancellationToken = default) =>
			GetTextureAsync((IFontImageSource)imageSource, scale, cancellationToken);

		public Task<IImageSourceServiceResult<Gdk.Texture>?> GetTextureAsync(IFontImageSource imageSource, float scale = 1, CancellationToken cancellationToken = default)
		{
			if (imageSource.IsEmpty)
				return Task.FromResult<IImageSourceServiceResult<Gdk.Texture>?>(null);

			try
			{
				cancellationToken.ThrowIfCancellationRequested();

				var font = imageSource.Font;
				var family = (FontManager as FontManager)?.ResolveFontFamily(font.Family) ?? font.Family;
				var texture = TextureLoader.FromGlyph(imageSource.Glyph, family, font.Size, imageSource.Color)
					?? throw new InvalidOperationException("Unable to generate font image.");

				return Task.FromResult<IImageSourceServiceResult<Gdk.Texture>?>(new ImageSourceServiceResult(texture, texture.Dispose));
			}
			catch (Exception ex)
			{
				Logger?.LogWarning(ex, "Unable to generate font image '{Glyph}'.", imageSource.Glyph);
				throw;
			}
		}
	}
}
