using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.Graphics;
using Xunit;
using Xunit.Sdk;

namespace Microsoft.Maui.DeviceTests
{
	/// <summary>
	/// A rendered GTK widget in straight (non-premultiplied) RGBA order.
	/// </summary>
	public sealed class GtkBitmap
	{
		internal GtkBitmap(byte[] rgba, int width, int height, int stride, byte[] png)
		{
			Rgba = rgba;
			Width = width;
			Height = height;
			Stride = stride;
			Png = png;
		}

		public byte[] Rgba { get; }

		public int Width { get; }

		public int Height { get; }

		public int Stride { get; }

		public byte[] Png { get; }
	}

	public static partial class AssertionExtensions
	{
		const int MaxCaptureFrames = 30;

		// Linux desktops have no soft keyboard, matching the Windows desktop helpers.
		public static Task WaitForKeyboardToShow(this Gtk.Widget view, int timeout = 1000) =>
			throw new NotImplementedException();

		public static Task WaitForKeyboardToHide(this Gtk.Widget view, int timeout = 1000) =>
			throw new NotImplementedException();

		public static Task SendValueToKeyboard(this Gtk.Widget view, char value, int timeout = 1000) =>
			throw new NotImplementedException();

		public static Task SendKeyboardReturnType(this Gtk.Widget view, ReturnType returnType, int timeout = 1000) =>
			throw new NotImplementedException();

		public static Task ShowKeyboardForView(this Gtk.Widget view, int timeout = 1000) =>
			throw new NotImplementedException();

		public static Task HideKeyboardForView(this Gtk.Widget view, int timeout = 1000, string? message = null) =>
			throw new NotImplementedException();

		public static Task WaitForFocused(this Gtk.Widget view, int timeout = 1000) =>
			WaitFor(() => view.ContainsFocus(), timeout, "The view did not receive focus.");

		public static Task WaitForUnFocused(this Gtk.Widget view, int timeout = 1000) =>
			WaitFor(() => !view.ContainsFocus(), timeout, "The view did not lose focus.");

		public static Task FocusView(this Gtk.Widget view, int timeout = 1000)
		{
			view.GrabFocus();
			return view.WaitForFocused(timeout);
		}

		// Entry-like widgets put keyboard focus on an internal Gtk.Text child.
		static bool ContainsFocus(this Gtk.Widget view)
		{
			if (view.HasFocus)
				return true;
			var focus = (view.GetRoot() as Gtk.Window)?.GetFocus();
			return focus is not null && focus.IsAncestor(view);
		}

		static async Task WaitFor(Func<bool> condition, int timeout, string message)
		{
			var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
			while (!condition())
			{
				if (DateTime.UtcNow > deadline)
					throw new TimeoutException(message);
				await Task.Delay(10);
			}
		}

		public static Task AttachAndRun(this Gtk.Widget view, Action action) =>
			view.AttachAndRun(() =>
			{
				action();
				return Task.FromResult(true);
			});

		public static Task<T> AttachAndRun<T>(this Gtk.Widget view, Func<T> action) =>
			view.AttachAndRun(() => Task.FromResult(action()));

		public static Task AttachAndRun(this Gtk.Widget view, Func<Task> action) =>
			view.AttachAndRun(async () =>
			{
				await action();
				return true;
			});

		public static async Task<T> AttachAndRun<T>(this Gtk.Widget view, Func<Task<T>> action)
		{
			// A view that is already in a window (for example a page in a test window) is used in place.
			if (view.GetRoot() is Gtk.Window)
			{
				await WaitForAllocationAsync(view);
				return await action();
			}

			// Center the view in a fresh toplevel so it receives its natural size, like the
			// Windows host grid. The intermediate box isolates it from MAUI root layout.
			var host = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			host.SetHalign(Gtk.Align.Center);
			host.SetValign(Gtk.Align.Center);
			host.Append(view);

			var window = Gtk.Window.New();
			window.SetDefaultSize(800, 600);
			window.SetChild(host);
			window.Present();

			try
			{
				await WaitForAllocationAsync(view);
				return await action();
			}
			finally
			{
				host.Remove(view);
				window.SetChild(null);
				window.Destroy();
				await Task.Delay(10);
			}
		}

		static async Task WaitForAllocationAsync(Gtk.Widget view)
		{
			// A widget that requests no size keeps a zero allocation, so also stop once the
			// window has laid out and painted a frame.
			for (var frame = 0; frame < MaxCaptureFrames; frame++)
			{
				if (view.GetMapped() && view.GetWidth() > 0 && view.GetHeight() > 0)
					return;
				await NextFrameAsync(view);
			}
		}

		static Task NextFrameAsync(Gtk.Widget widget)
		{
			var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			if (!widget.GetMapped())
			{
				// Tick callbacks only fire for mapped widgets.
				_ = Task.Delay(16).ContinueWith(_ => tcs.TrySetResult(), TaskScheduler.FromCurrentSynchronizationContext());
				return tcs.Task;
			}

			widget.AddTickCallback((_, _) =>
			{
				tcs.TrySetResult();
				return false;
			});
			widget.QueueDraw();
			return tcs.Task;
		}

		public static Task<GtkBitmap> ToBitmap(this Gtk.Widget view, IMauiContext mauiContext) =>
			view.AttachAndRun(async () =>
			{
				for (var frame = 0; ; frame++)
				{
					if (Capture(view) is { } bitmap)
						return bitmap;
					if (frame >= MaxCaptureFrames)
						throw new InvalidOperationException("GTK did not produce a render node for the view.");
					await NextFrameAsync(view);
				}
			});

		static GtkBitmap? Capture(Gtk.Widget view)
		{
			var width = view.GetWidth();
			var height = view.GetHeight();
			if (width <= 0 || height <= 0)
				return null;

			var renderer = view.GetNative()?.GetRenderer();
			if (renderer is null)
				return null;

			using var paintable = Gtk.WidgetPaintable.New(view);
			using var snapshot = Gtk.Snapshot.New();
			paintable.Snapshot(snapshot, width, height);
			var node = snapshot.ToNode();
			if (node is null)
				return null;

			var bounds = Graphene.Rect.Alloc();
			bounds.Init(0, 0, width, height);
			using var texture = renderer.RenderTexture(node, bounds);

			using var downloader = Gdk.TextureDownloader.New(texture);
			downloader.SetFormat(Gdk.MemoryFormat.R8g8b8a8);
			using var bytes = downloader.DownloadBytes(out var stride);
			var rgba = bytes.GetRegionSpan<byte>(0, bytes.GetSize()).ToArray();

			using var png = texture.SaveToPngBytes();
			var pngData = png is null ? Array.Empty<byte>() : png.GetRegionSpan<byte>(0, png.GetSize()).ToArray();

			return new GtkBitmap(rgba, texture.GetWidth(), texture.GetHeight(), checked((int)stride), pngData);
		}

		public static string ToBase64String(this GtkBitmap bitmap) =>
			Convert.ToBase64String(bitmap.Png);

		public static string CreateColorAtPointError(this GtkBitmap bitmap, Color expectedColor, int x, int y) =>
			CreateColorError(bitmap, $"Expected {expectedColor} at point {x},{y} in rendered view.");

		public static string CreateColorError(this GtkBitmap bitmap, string message) =>
			$"{message} This is what it looked like:<img>{bitmap.ToBase64String()}</img>";

		public static string CreateEqualError(this GtkBitmap bitmap, GtkBitmap other, string message) =>
			$"{message} This is what it looked like: <img>{bitmap.ToBase64String()}</img> and <img>{other.ToBase64String()}</img>";

		public static string CreateScreenshotError(this GtkBitmap bitmap, string message) =>
			$"{message} This is what it looked like:<img>{bitmap.ToBase64String()}</img>";

		public static Color ColorAtPoint(this GtkBitmap bitmap, int x, int y)
		{
			var offset = bitmap.Stride * y + 4 * x;
			var data = bitmap.Rgba;
			return Color.FromRgba(data[offset], data[offset + 1], data[offset + 2], data[offset + 3]);
		}

		static bool IsColorAt(this GtkBitmap bitmap, Color color, int x, int y, double tolerance)
		{
			var offset = bitmap.Stride * y + 4 * x;
			var data = bitmap.Rgba;
			return Math.Abs(data[offset] / 255.0 - color.Red) <= tolerance
				&& Math.Abs(data[offset + 1] / 255.0 - color.Green) <= tolerance
				&& Math.Abs(data[offset + 2] / 255.0 - color.Blue) <= tolerance
				&& Math.Abs(data[offset + 3] / 255.0 - color.Alpha) <= tolerance;
		}

		// Values are 8-bit, so allow one quantization step when comparing to a floating-point color.
		const double DefaultColorTolerance = 1.0 / 255.0;

		public static GtkBitmap AssertColorAtPoint(this GtkBitmap bitmap, Color expectedColor, int x, int y, double? tolerance = null)
		{
			Assert.True(bitmap.IsColorAt(expectedColor, x, y, tolerance ?? DefaultColorTolerance),
				bitmap.CreateColorAtPointError(expectedColor, x, y) + $" Found {bitmap.ColorAtPoint(x, y)}.");
			return bitmap;
		}

		public static GtkBitmap AssertColorAtCenter(this GtkBitmap bitmap, Color expectedColor) =>
			bitmap.AssertColorAtPoint(expectedColor, bitmap.Width / 2, bitmap.Height / 2);

		public static GtkBitmap AssertColorAtBottomLeft(this GtkBitmap bitmap, Color expectedColor) =>
			bitmap.AssertColorAtPoint(expectedColor, 0, bitmap.Height - 1);

		public static GtkBitmap AssertColorAtBottomRight(this GtkBitmap bitmap, Color expectedColor) =>
			bitmap.AssertColorAtPoint(expectedColor, bitmap.Width - 1, bitmap.Height - 1);

		public static GtkBitmap AssertColorAtTopLeft(this GtkBitmap bitmap, Color expectedColor) =>
			bitmap.AssertColorAtPoint(expectedColor, 0, 0);

		public static GtkBitmap AssertColorAtTopRight(this GtkBitmap bitmap, Color expectedColor) =>
			bitmap.AssertColorAtPoint(expectedColor, bitmap.Width - 1, 0);

		public static async Task<GtkBitmap> AssertColorAtPointAsync(this Gtk.Widget view, Color expectedColor, int x, int y, IMauiContext mauiContext) =>
			(await view.ToBitmap(mauiContext)).AssertColorAtPoint(expectedColor, x, y);

		public static async Task<GtkBitmap> AssertColorsAtPointsAsync(this Gtk.Widget view, Color[] colors, Point[] points, IMauiContext mauiContext)
		{
			var bitmap = await view.ToBitmap(mauiContext);
			for (var i = 0; i < points.Length; i++)
				bitmap.AssertColorAtPoint(colors[i], (int)points[i].X, (int)points[i].Y);
			return bitmap;
		}

		public static async Task<GtkBitmap> AssertColorAtCenterAsync(this Gtk.Widget view, Color expectedColor, IMauiContext mauiContext) =>
			(await view.ToBitmap(mauiContext)).AssertColorAtCenter(expectedColor);

		public static async Task<GtkBitmap> AssertColorAtBottomLeft(this Gtk.Widget view, Color expectedColor, IMauiContext mauiContext) =>
			(await view.ToBitmap(mauiContext)).AssertColorAtBottomLeft(expectedColor);

		public static async Task<GtkBitmap> AssertColorAtBottomRight(this Gtk.Widget view, Color expectedColor, IMauiContext mauiContext) =>
			(await view.ToBitmap(mauiContext)).AssertColorAtBottomRight(expectedColor);

		public static async Task<GtkBitmap> AssertColorAtTopLeft(this Gtk.Widget view, Color expectedColor, IMauiContext mauiContext) =>
			(await view.ToBitmap(mauiContext)).AssertColorAtTopLeft(expectedColor);

		public static async Task<GtkBitmap> AssertColorAtTopRight(this Gtk.Widget view, Color expectedColor, IMauiContext mauiContext) =>
			(await view.ToBitmap(mauiContext)).AssertColorAtTopRight(expectedColor);

		public static async Task<GtkBitmap> AssertContainsColor(this Gtk.Widget view, Color expectedColor, IMauiContext mauiContext, double? tolerance = null) =>
			await (await view.ToBitmap(mauiContext)).AssertContainsColor(expectedColor, tolerance: tolerance);

		public static async Task<GtkBitmap> AssertDoesNotContainColor(this Gtk.Widget view, Color unexpectedColor, IMauiContext mauiContext) =>
			await (await view.ToBitmap(mauiContext)).AssertDoesNotContainColor(unexpectedColor);

		public static Task<GtkBitmap> AssertContainsColor(this GtkBitmap bitmap, Color expectedColor, Func<RectF, RectF>? withinRectModifier = null, double? tolerance = null)
		{
			var rect = new RectF(0, 0, bitmap.Width, bitmap.Height);
			if (withinRectModifier is not null)
				rect = withinRectModifier(rect);
			var colorTolerance = tolerance ?? DefaultColorTolerance;

			return Task.Run(() =>
			{
				for (var x = (int)rect.X; x < (int)rect.Width; x++)
				{
					for (var y = (int)rect.Y; y < (int)rect.Height; y++)
					{
						if (bitmap.IsColorAt(expectedColor, x, y, colorTolerance))
							return bitmap;
					}
				}

				throw new XunitException(bitmap.CreateColorError($"Color {expectedColor} not found."));
			});
		}

		public static Task<GtkBitmap> AssertDoesNotContainColor(this GtkBitmap bitmap, Color unexpectedColor, Func<RectF, RectF>? withinRectModifier = null)
		{
			var rect = new RectF(0, 0, bitmap.Width, bitmap.Height);
			if (withinRectModifier is not null)
				rect = withinRectModifier(rect);

			return Task.Run(() =>
			{
				for (var x = (int)rect.X; x < (int)rect.Width; x++)
				{
					for (var y = (int)rect.Y; y < (int)rect.Height; y++)
					{
						if (bitmap.IsColorAt(unexpectedColor, x, y, DefaultColorTolerance))
							throw new XunitException(bitmap.CreateColorError($"Color {unexpectedColor} was found at point {x}, {y}."));
					}
				}

				return bitmap;
			});
		}

		public static Task AssertEqualAsync(this GtkBitmap bitmap, GtkBitmap other)
		{
			Assert.NotNull(bitmap);
			Assert.NotNull(other);
			Assert.Equal(bitmap.Width, other.Width);
			Assert.Equal(bitmap.Height, other.Height);

			for (var y = 0; y < bitmap.Height; y++)
			{
				var first = bitmap.Rgba.AsSpan(y * bitmap.Stride, bitmap.Width * 4);
				var second = other.Rgba.AsSpan(y * other.Stride, other.Width * 4);
				if (!first.SequenceEqual(second))
					throw new XunitException(bitmap.CreateEqualError(other, "Images did not match."));
			}

			return Task.CompletedTask;
		}

		public static async Task ThrowScreenshot(this Gtk.Widget view, IMauiContext mauiContext, string? message = null, Exception? ex = null)
		{
			var bitmap = await view.ToBitmap(mauiContext);
			if (ex is null)
				throw new XunitException(bitmap.CreateScreenshotError(message ?? "There was an error."));
			else
				throw new XunitException(bitmap.CreateScreenshotError(message ?? "There was an error: " + ex.Message), ex);
		}

		public static bool IsAccessibilityElement(this Gtk.Widget platformView) =>
			platformView.GetAccessibleRole() != Gtk.AccessibleRole.Presentation
				&& platformView.GetAccessibleRole() != Gtk.AccessibleRole.None;

		public static bool IsExcludedWithChildren(this Gtk.Widget platformView) =>
			throw new NotImplementedException();
	}
}
