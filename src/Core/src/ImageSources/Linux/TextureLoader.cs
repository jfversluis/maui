#nullable enable
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.Maui
{
	internal static class TextureLoader
	{
		const int CairoAntialiasGray = 2;

		static readonly ConditionalWeakTable<Gdk.Texture, GdkPixbuf.PixbufAnimation> Animations = new();

		internal static Gdk.Texture FromBytes(byte[] bytes)
		{
			using var glibBytes = GLib.Bytes.New(bytes.AsSpan());
			if (IsGif(bytes) && FromAnimation(glibBytes) is Gdk.Texture firstFrame)
				return firstFrame;

			return Gdk.Texture.NewFromBytes(glibBytes);
		}

		internal static Gdk.Texture FromFile(string path)
		{
			Span<byte> header = stackalloc byte[4];
			using (var file = File.OpenRead(path))
			{
				if (file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length || !IsGif(header))
					return Gdk.Texture.NewFromFilename(path);
			}

			return FromBytes(File.ReadAllBytes(path));
		}

		/// <summary>
		/// Gets the animation whose first frame is <paramref name="texture"/>, if the texture was loaded from an animated image.
		/// </summary>
		internal static GdkPixbuf.PixbufAnimation? GetAnimation(Gdk.Texture texture) =>
			Animations.TryGetValue(texture, out var animation) ? animation : null;

		static bool IsGif(ReadOnlySpan<byte> data) =>
			data.StartsWith("GIF8"u8);

		static Gdk.Texture? FromAnimation(GLib.Bytes bytes)
		{
			using var stream = Gio.MemoryInputStream.NewFromBytes(bytes);
			GdkPixbuf.PixbufAnimation? animation;
			try
			{
				animation = GdkPixbuf.PixbufAnimation.NewFromStream(stream, null);
			}
			catch (GLib.GException)
			{
				return null;
			}

			if (animation is null)
				return null;

			if (animation.IsStaticImage())
			{
				animation.Dispose();
				return null;
			}

			// The texture is the still image shown until the animation plays, as on the other platforms.
			var firstFrame = Gdk.Texture.NewForPixbuf(animation.GetStaticImage());
			Animations.AddOrUpdate(firstFrame, animation);
			return firstFrame;
		}

		internal static async Task<Gdk.Texture?> FromStreamAsync(Stream stream, CancellationToken cancellationToken)
		{
			using var memory = new MemoryStream();
			await stream.CopyToAsync(memory, cancellationToken);
			return memory.Length == 0 ? null : FromBytes(memory.ToArray());
		}

		internal static string? ResolveFilePath(string file)
		{
			if (Path.IsPathRooted(file))
				return File.Exists(file) ? file : null;

			var baseDirectory = AppContext.BaseDirectory;
			var resolved = ResolveInDirectory(baseDirectory, file);
			if (resolved is not null || Path.HasExtension(file))
				return resolved;

			// Like the other platforms, image resources can be referenced without their extension.
			foreach (var extension in ImageExtensions)
			{
				resolved = ResolveInDirectory(baseDirectory, file + extension);
				if (resolved is not null)
					return resolved;
			}

			return null;
		}

		static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp"];

		static string? ResolveInDirectory(string baseDirectory, string file)
		{
			var candidate = Path.Combine(baseDirectory, file);
			if (File.Exists(candidate))
				return candidate;

			var fileName = Path.GetFileName(file);
			candidate = Path.Combine(baseDirectory, fileName);
			if (File.Exists(candidate))
				return candidate;

			// Image resources are packaged with lowercase names, so "Fruits.jpg" must find
			// "fruits.jpg" on case-sensitive file systems too, as it does on the other platforms.
			var lowerFileName = fileName.ToLowerInvariant();
			if (lowerFileName == fileName)
				return null;

			candidate = Path.Combine(baseDirectory, lowerFileName);
			return File.Exists(candidate) ? candidate : null;
		}

		internal static Gdk.Texture? FromGlyph(string glyph, string? fontFamily, double size, Graphics.Color? color)
		{
			if (string.IsNullOrEmpty(glyph))
				return null;

			size = size > 0 ? size : 24;
			var surfaceSize = Math.Max((int)(size * 1.4) + 4, 16);

			using var surface = new Cairo.ImageSurface(Cairo.Format.Argb32, surfaceSize, surfaceSize);
			using var context = new Cairo.Context(surface);

			color ??= Graphics.Colors.Black;
			Cairo.Internal.Context.SetSourceRgba(context.Handle, color.Red, color.Green, color.Blue, color.Alpha);

			// The glyph is drawn into a transparent texture, so subpixel antialiasing from the
			// system font settings would leave colored fringes.
			var fontOptions = CairoNative.cairo_font_options_create();
			try
			{
				// SAFETY: The options are owned here, and the using declaration keeps the context alive.
				unsafe
				{
					CairoNative.cairo_font_options_set_antialias(fontOptions, CairoAntialiasGray);
					CairoNative.cairo_set_font_options(context.Handle.DangerousGetHandle(), fontOptions);
				}
			}
			finally
			{
				// SAFETY: Cairo copied the options, so the allocation is released exactly once.
				unsafe
				{
					CairoNative.cairo_font_options_destroy(fontOptions);
				}
			}

			using var layout = PangoCairo.Functions.CreateLayout(context);
			using var fontDescription = Pango.FontDescription.New();
			if (!string.IsNullOrEmpty(fontFamily))
				fontDescription.SetFamily(fontFamily);
			fontDescription.SetAbsoluteSize(size * Pango.Constants.SCALE);
			layout.SetFontDescription(fontDescription);
			layout.SetText(glyph, -1);

			layout.GetPixelSize(out var textWidth, out var textHeight);
			Cairo.Internal.Context.MoveTo(context.Handle, (surfaceSize - textWidth) / 2.0, (surfaceSize - textHeight) / 2.0);
			PangoCairo.Functions.ShowLayout(context, layout);
			Cairo.Internal.Surface.Flush(surface.Handle);

			var path = Path.Combine(Path.GetTempPath(), $"maui_glyph_{Guid.NewGuid():N}.png");
			try
			{
				// SAFETY: The using declaration keeps the surface alive during this synchronous call.
				var status = unsafe (CairoNative.cairo_surface_write_to_png(surface.Handle.DangerousGetHandle(), path));
				if (status != 0)
					throw new IOException($"Cairo could not write the glyph image (status {status}).");
				return Gdk.Texture.NewFromFilename(path);
			}
			finally
			{
				File.Delete(path);
			}
		}

		static class CairoNative
		{
			[DllImport("libcairo.so.2")]
			internal static safe extern nint cairo_font_options_create();

			/// <safety>Pass a live Cairo font options allocation.</safety>
			[DllImport("libcairo.so.2")]
			internal static unsafe extern void cairo_font_options_set_antialias(nint options, int antialias);

			/// <safety>Release exactly one owned Cairo font options allocation.</safety>
			[DllImport("libcairo.so.2")]
			internal static unsafe extern void cairo_font_options_destroy(nint options);

			/// <safety>The context and font options must remain live during the call.</safety>
			[DllImport("libcairo.so.2")]
			internal static unsafe extern void cairo_set_font_options(nint context, nint options);

			/// <safety>Pass a live Cairo surface and a valid output file name.</safety>
			[DllImport("libcairo.so.2")]
			internal static unsafe extern int cairo_surface_write_to_png(nint surface, [MarshalAs(UnmanagedType.LPUTF8Str)] string filename);
		}
	}
}
