#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Media
{
	partial class ScreenshotImplementation : IScreenshot, IViewScreenshot
	{
		public bool IsCaptureSupported => true;

		public Task<IScreenshotResult> CaptureAsync() =>
			PlatformUtils.InvokeOnMainThreadAsync<IScreenshotResult>(() =>
			{
				var window = PlatformUtils.GetActiveWindow()
					?? throw new InvalidOperationException("Cannot capture a screenshot because the GTK application has no active window.");
				return CaptureWidget(window);
			});

		public Task<IScreenshotResult?> CaptureViewAsync(object platformView)
		{
			if (platformView is not Gtk.Widget widget)
				return Task.FromResult<IScreenshotResult?>(null);

			return PlatformUtils.InvokeOnMainThreadAsync<IScreenshotResult?>(() => CaptureWidget(widget));
		}

		static ScreenshotResult CaptureWidget(Gtk.Widget widget)
		{
			var width = widget.GetWidth();
			var height = widget.GetHeight();
			if (width <= 0 || height <= 0)
				throw new InvalidOperationException("Cannot capture a GTK widget before it has a non-zero allocation.");

			var renderer = widget.GetNative()?.GetRenderer()
				?? throw new InvalidOperationException("Cannot capture a GTK widget that is not attached to a native renderer.");

			using var snapshot = Gtk.Snapshot.New();
			if (widget is Gtk.Window window)
			{
				var child = window.GetChild()
					?? throw new InvalidOperationException("Cannot capture a GTK window without content.");
				window.SnapshotChild(child, snapshot);
			}
			else if (widget.GetParent() is Gtk.Widget parent)
			{
				parent.SnapshotChild(widget, snapshot);
			}
			else
			{
				throw new InvalidOperationException("Cannot capture a GTK widget that is not attached to a parent.");
			}

			var node = snapshot.ToNode()
				?? throw new InvalidOperationException("GTK did not produce a render node for the requested screenshot.");
			using var texture = renderer.RenderTexture(node, null);
			using var png = texture.SaveToPngBytes()
				?? throw new InvalidOperationException("GTK could not encode the screenshot as PNG.");
			var pngSize = png.GetSize();
			if (pngSize == 0)
				throw new InvalidOperationException("GTK encoded an empty screenshot.");

			return new ScreenshotResult(png.GetRegionSpan<byte>(0, pngSize).ToArray(), texture.GetWidth(), texture.GetHeight());
		}
	}

	partial class ScreenshotResult
	{
		readonly byte[] png;

		internal ScreenshotResult(byte[] png, int width, int height)
		{
			this.png = png;
			Width = width;
			Height = height;
		}

		Task<Stream> PlatformOpenReadAsync(ScreenshotFormat format, int quality) =>
			Task.FromResult<Stream>(new MemoryStream(Encode(format, quality), writable: false));

		Task PlatformCopyToAsync(Stream destination, ScreenshotFormat format, int quality)
		{
			ArgumentNullException.ThrowIfNull(destination);
			return destination.WriteAsync(Encode(format, quality)).AsTask();
		}

		byte[] Encode(ScreenshotFormat format, int quality)
		{
			if (format == ScreenshotFormat.Png)
				return png;

			using var loader = GdkPixbuf.PixbufLoader.New();
			loader.Write(png);
			loader.Close();

			using var pixbuf = loader.GetPixbuf()
				?? throw new InvalidOperationException("GTK could not decode the screenshot.");
			using var output = Gio.MemoryOutputStream.NewResizable();

			var saved = pixbuf.SaveToStreamv(
				output,
				"jpeg",
				new[] { "quality" },
				new[] { Math.Clamp(quality, 0, 100).ToString(CultureInfo.InvariantCulture) },
				null);
			if (!saved)
				throw new InvalidOperationException("GTK could not encode the screenshot as JPEG.");

			output.Close(null);
			using var bytes = output.StealAsBytes();
			return bytes.GetRegionSpan<byte>(0, bytes.GetSize()).ToArray();
		}
	}
}
