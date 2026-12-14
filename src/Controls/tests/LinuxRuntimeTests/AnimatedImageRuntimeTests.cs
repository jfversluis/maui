#if NET11_0_OR_GREATER
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public sealed class AnimatedImageRuntimeTests
{
	// A 1x1 GIF that loops forever between a red and a blue frame, each shown for 50 ms.
	static readonly byte[] RedBlueGif =
	[
		.. "GIF89a"u8, 0x01, 0x00, 0x01, 0x00, 0x80, 0x00, 0x00,
		0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF,
		0x21, 0xFF, 0x0B, .. "NETSCAPE2.0"u8, 0x03, 0x01, 0x00, 0x00, 0x00,
		0x21, 0xF9, 0x04, 0x00, 0x05, 0x00, 0x00, 0x00,
		0x2C, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x02, 0x02, 0x44, 0x01, 0x00,
		0x21, 0xF9, 0x04, 0x00, 0x05, 0x00, 0x00, 0x00,
		0x2C, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x02, 0x02, 0x4C, 0x01, 0x00,
		0x3B,
	];

	[GtkRuntimeFact]
	public void AnimatedGif_PlaysOnlyWhileAnimationIsPlaying()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var context = GtkTestMainLoop.AcquireDefaultContext();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();

		var path = Path.Combine(Path.GetTempPath(), $"maui_animated_{Guid.NewGuid():N}.gif");
		File.WriteAllBytes(path, RedBlueGif);
		var image = new Image { Source = ImageSource.FromFile(path) };
		var picture = (Gtk.Picture)image.ToPlatform(new MauiContext(app.Services));
		try
		{
			Assert.True(RunUntil(() => picture.GetPaintable() is not null, 2000), "The GIF was not loaded.");
			var stoppedColor = CenterColor(picture);
			Assert.False(RunUntil(() => CenterColor(picture) != stoppedColor, 400), "The GIF animated before IsAnimationPlaying was set.");

			image.IsAnimationPlaying = true;
			Assert.True(RunUntil(() => CenterColor(picture) == "blue", 1000), "The GIF did not advance to its second frame.");
			Assert.True(RunUntil(() => CenterColor(picture) == "red", 1000), "The GIF did not loop back to its first frame.");

			image.IsAnimationPlaying = false;
			var pausedColor = CenterColor(picture);
			Assert.False(RunUntil(() => CenterColor(picture) != pausedColor, 400), "The GIF kept animating after IsAnimationPlaying was cleared.");
		}
		finally
		{
			image.Handler?.DisconnectHandler();
			File.Delete(path);
		}
	}

	static bool RunUntil(Func<bool> condition, int timeoutMilliseconds)
	{
		var deadline = Environment.TickCount64 + timeoutMilliseconds;
		while (Environment.TickCount64 < deadline)
		{
			while (GtkTestMainLoop.Pending())
				GtkTestMainLoop.Iterate();
			if (condition())
				return true;
			Thread.Sleep(5);
		}

		return condition();
	}

	static string CenterColor(Gtk.Picture picture)
	{
		if (picture.GetPaintable() is not Gdk.Texture texture)
			return "none";

		var pixels = new byte[4];
		GtkTestTexture.Download(texture, pixels, 4);
		// Downloaded pixels are BGRA.
		return pixels[2] > 200 && pixels[0] < 50 ? "red"
			: pixels[0] > 200 && pixels[2] < 50 ? "blue"
			: Convert.ToHexString(pixels);
	}
}
#endif
