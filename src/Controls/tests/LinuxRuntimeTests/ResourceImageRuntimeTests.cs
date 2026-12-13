#if NET11_0_OR_GREATER
using System.Runtime.InteropServices;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public sealed class ResourceImageRuntimeTests
{
	[GtkRuntimeFact]
	public void ProcessedSvgImages_HaveDistinctExpectedPixels()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();

		AssertTexture("red.png", red: true);
		AssertTexture("blue.png", red: false);
	}

	[GtkRuntimeFact]
	public async Task FileImageSource_ResolvesResourceNameWithoutExtension()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();

		var service = new FileImageSourceService();
		using var result = await service.GetTextureAsync(new FileImageSource { File = "red" });

		Assert.NotNull(result);
		Assert.Equal(16, result.Value.GetWidth());
	}

	[GtkRuntimeFact]
	public async Task FileImageSource_ResolvesResourceNameCaseInsensitively()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();

		var service = new FileImageSourceService();
		using var result = await service.GetTextureAsync(new FileImageSource { File = "Red.png" });

		Assert.NotNull(result);
		Assert.Equal(16, result.Value.GetWidth());
	}

	static void AssertTexture(string name, bool red)
	{
		var path = Path.Combine(AppContext.BaseDirectory, name);
		Assert.True(File.Exists(path), $"Processed image was not copied to '{path}'.");

		using var texture = Gdk.Texture.NewFromFilename(path);
		Assert.Equal(16, texture.GetWidth());
		Assert.Equal(16, texture.GetHeight());

		var pixels = new byte[16 * 16 * 4];
		GtkTestTexture.Download(texture, pixels, 16 * 4);
		var offset = ((8 * 16) + 8) * 4;
		if (red)
		{
			Assert.True(pixels[offset + 2] > 240 && pixels[offset + 1] < 15 && pixels[offset] < 15,
				$"Expected a red center pixel, got {Convert.ToHexString(pixels.AsSpan(offset, 4))}.");
		}
		else
		{
			Assert.True(pixels[offset] > 240 && pixels[offset + 1] < 15 && pixels[offset + 2] < 15,
				$"Expected a blue center pixel, got {Convert.ToHexString(pixels.AsSpan(offset, 4))}.");
		}
	}

}
#endif
