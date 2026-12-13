using System;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.Maui.DeviceTests.Stubs
{
	public partial class CountedImageSourceServiceStub
	{
		public Task<IImageSourceServiceResult<Gdk.Texture>> GetTextureAsync(IImageSource imageSource, float scale = 1, CancellationToken cancellationToken = default) =>
			GetTextureAsync((ICountedImageSourceStub)imageSource, scale, cancellationToken);

		public async Task<IImageSourceServiceResult<Gdk.Texture>> GetTextureAsync(ICountedImageSourceStub imageSource, float scale = 1, CancellationToken cancellationToken = default)
		{
			try
			{
				Starting.Set();

				// simulate actual work
				var texture = await Task.Run(() =>
				{
					if (imageSource.Wait)
						DoWork.WaitOne();

					if (imageSource.FailWhenCancelled && cancellationToken.IsCancellationRequested)
						throw new InvalidOperationException("Unable to load image after the load was cancelled.");

					return BaseImageSourceServiceTests.CreateTexture(100, 100, imageSource.Color);
				}).ConfigureAwait(false);

				return new ImageSourceServiceResult(texture, imageSource.IsResolutionDependent, texture.Dispose);
			}
			finally
			{
				Finishing.Set();
			}
		}
	}
}
