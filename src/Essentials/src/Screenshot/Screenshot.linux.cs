#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Media
{
	partial class ScreenshotImplementation : IPlatformScreenshot, IScreenshot, IViewScreenshot
	{
		public bool IsCaptureSupported => true;

		const int MaxCaptureFrames = 10;

		public Task<IScreenshotResult> CaptureAsync() =>
			PlatformUtils.InvokeOnMainThreadAsync<IScreenshotResult>(() =>
			{
				var window = PlatformUtils.GetActiveWindow()
					?? throw new InvalidOperationException("Cannot capture a screenshot because the GTK application has no active window.");
				return CaptureWhenLaidOutAsync(window);
			});

		public Task<IScreenshotResult?> CaptureAsync(Gtk.Widget widget) =>
			PlatformUtils.InvokeOnMainThreadAsync<IScreenshotResult?>(async () => await CaptureWhenLaidOutAsync(widget));

		// GTK produces no render node while a widget has a pending allocation, for example right
		// after the click that requested the capture changed the layout; retry on later frames.
		static async Task<IScreenshotResult> CaptureWhenLaidOutAsync(Gtk.Widget widget)
		{
			for (var frame = 0; ; frame++)
			{
				if (CaptureWidget(widget) is { } result)
					return result;
				if (frame >= MaxCaptureFrames)
					throw new InvalidOperationException("GTK did not produce a render node for the requested screenshot.");
				await NextFrameAsync(widget);
			}
		}

		static Task NextFrameAsync(Gtk.Widget widget)
		{
			var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			widget.AddTickCallback((_, _) =>
			{
				tcs.TrySetResult();
				return false;
			});
			widget.QueueDraw();
			return tcs.Task;
		}

		public Task<IScreenshotResult?> CaptureViewAsync(object platformView) =>
			platformView is Gtk.Widget widget
				? CaptureAsync(widget)
				: Task.FromResult<IScreenshotResult?>(null);

		static ScreenshotResult? CaptureWidget(Gtk.Widget widget)
		{
			// GTK does not snapshot native (toplevel) widgets, so capture a window through its content.
			if (widget is Gtk.Window window)
				widget = window.GetChild()
					?? throw new InvalidOperationException("Cannot capture a GTK window without content.");

			var width = widget.GetWidth();
			var height = widget.GetHeight();
			if (width <= 0 || height <= 0)
				throw new InvalidOperationException("Cannot capture a GTK widget before it has a non-zero allocation.");

			var renderer = widget.GetNative()?.GetRenderer()
				?? throw new InvalidOperationException("Cannot capture a GTK widget that is not attached to a native renderer.");

			using var paintable = Gtk.WidgetPaintable.New(widget);
			using var snapshot = Gtk.Snapshot.New();
			paintable.Snapshot(snapshot, width, height);

			var node = snapshot.ToNode();
			if (node is null)
				return null;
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
