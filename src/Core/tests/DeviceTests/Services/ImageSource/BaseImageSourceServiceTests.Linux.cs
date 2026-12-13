using System;
using System.IO;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;

namespace Microsoft.Maui.DeviceTests
{
	public abstract partial class BaseImageSourceServiceTests
	{
		public static string CreateBitmapFile(int width, int height, Color color, string filename = null)
		{
			filename ??= Guid.NewGuid().ToString("N") + ".png";
			if (!Path.IsPathRooted(filename))
			{
				filename = Path.Combine(FileSystem.CacheDirectory, Guid.NewGuid().ToString("N"), filename);
			}
			Directory.CreateDirectory(Path.GetDirectoryName(filename));

			using var texture = CreateTexture(width, height, color);
			if (!texture.SaveToPng(filename))
				throw new IOException($"Failed to save the test bitmap to '{filename}'.");

			return filename;
		}

		public static Gdk.Texture CreateTexture(int width, int height, Color color)
		{
			color.ToRgba(out var r, out var g, out var b, out var a);

			var pixels = new byte[width * height * 4];
			for (var i = 0; i < pixels.Length; i += 4)
			{
				pixels[i] = r;
				pixels[i + 1] = g;
				pixels[i + 2] = b;
				pixels[i + 3] = a;
			}

			using var bytes = GLib.Bytes.New(pixels.AsSpan());
			return Gdk.MemoryTexture.New(width, height, Gdk.MemoryFormat.R8g8b8a8, bytes, (nuint)(width * 4));
		}
	}
}
