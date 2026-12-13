using System.Diagnostics;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;
using Xunit;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class ShapeRenderingTests(ITestOutputHelper output)
{
	[GtkRuntimeFact]
	public void PolylineAndPolygon_PaintTheirPoints()
	{
		var polyline = new Polyline
		{
			Points = new PointCollection { new(20, 20), new(250, 50), new(20, 120) },
			Stroke = new SolidColorBrush(Colors.Red),
			StrokeThickness = 20,
			StrokeLineJoin = PenLineJoin.Round,
		};
		AssertShapePaints("polyline", polyline, (135, 35), isRed: true);

		var polygon = new Polygon
		{
			Points = new PointCollection { new(10, 10), new(190, 10), new(190, 190), new(10, 190) },
			Fill = new SolidColorBrush(Colors.Red),
			Stroke = new SolidColorBrush(Colors.Red),
			StrokeThickness = 3,
		};
		AssertShapePaints("polygon", polygon, (100, 100), isRed: true,
			mutate: () => polygon.Points.Add(new(240, 240)),
			probeAfter: (200, 225));

		var path = new Microsoft.Maui.Controls.Shapes.Path
		{
			Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString("M 10,10 L 190,10 190,190 10,190 Z")!,
			Fill = new SolidColorBrush(Colors.Red),
		};
		AssertShapePaints("path", path, (100, 100), isRed: true);
	}

	void AssertShapePaints(string phase, Shape shape, (int X, int Y) probe, bool isRed, Action? mutate = null, (int X, int Y)? probeAfter = null)
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var context = new MauiContext(app.Services);
		shape.WidthRequest = 250;
		shape.HeightRequest = 250;
		var widget = (Gtk.Widget)shape.ToPlatform(context);
		using var root = Gtk.Fixed.New();
		using var background = Gtk.DrawingArea.New();
		background.SetContentWidth(300);
		background.SetContentHeight(300);
		background.SetDrawFunc((area, cr, width, height) =>
		{
			cr.SetSourceRgba(1, 1, 1, 1);
			cr.Rectangle(0, 0, width, height);
			cr.Fill();
		});
		root.Put(background, 0, 0);
		root.Put(widget, 0, 0);
		using var window = Gtk.Window.New();
		window.SetChild(root);
		window.SetDefaultSize(300, 300);
		((IView)shape).Measure(250, 250);
		shape.Handler!.PlatformArrange(new Rect(0, 0, 250, 250));
		widget.SetSizeRequest(250, 250);
		window.Present();

		try
		{
			AssertPainted(phase, probe);
			if (mutate is not null)
			{
				mutate();
				AssertPainted($"{phase}-mutated", probeAfter!.Value);
			}
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			shape.Handler?.DisconnectHandler();
			root.Remove(widget);
			widget.Dispose();
		}

		void AssertPainted(string name, (int X, int Y) p)
		{
			var timer = Stopwatch.StartNew();
			using var paintable = Gtk.WidgetPaintable.New(root);
			var bounds = Graphene.Rect.Alloc();
			bounds.Init(0, 0, 300, 300);
			byte[]? pixels = null;
			bool painted = false;
			while (timer.Elapsed < TimeSpan.FromSeconds(5))
			{
				GtkTestMainLoop.Iterate();
				using var snapshot = Gtk.Snapshot.New();
				paintable.Snapshot(snapshot, 300, 300);
				var node = snapshot.ToNode();
				var renderer = root.GetNative()?.GetRenderer();
				if (node == null || renderer == null)
					continue;

				using var texture = renderer.RenderTexture(node, bounds);
				if (texture.GetWidth() != 300 || texture.GetHeight() != 300)
					continue;

				pixels = new byte[300 * 300 * 4];
				GtkTestTexture.Download(texture, pixels, 300 * 4);
				painted = IsRed(pixels, p.X, p.Y) == isRed && IsWhite(pixels, 280, 280);
				if (painted || timer.Elapsed > TimeSpan.FromSeconds(4.5))
				{
					var artifacts = Environment.GetEnvironmentVariable("GTK_TEST_ARTIFACTS");
					if (!string.IsNullOrEmpty(artifacts))
					{
						Directory.CreateDirectory(artifacts);
						texture.SaveToPng(System.IO.Path.Combine(artifacts, $"shape-{name}.png"));
					}
				}
				if (painted)
					break;
				Thread.Sleep(1);
			}

			output.WriteLine($"{name}: probe={Pixel(pixels, p.X, p.Y)}, allocation={widget.GetAllocatedWidth()}x{widget.GetAllocatedHeight()}");
			Assert.True(painted, $"{name} did not paint its geometry; probe={Pixel(pixels, p.X, p.Y)}.");
		}
	}

	static bool IsRed(byte[] pixels, int x, int y)
	{
		int offset = (y * 300 + x) * 4;
		return pixels[offset + 2] > 240 && pixels[offset + 1] < 15 && pixels[offset] < 15 && pixels[offset + 3] > 240;
	}

	static bool IsWhite(byte[] pixels, int x, int y)
	{
		int offset = (y * 300 + x) * 4;
		return pixels[offset] > 240 && pixels[offset + 1] > 240 && pixels[offset + 2] > 240 && pixels[offset + 3] > 240;
	}

	static string Pixel(byte[]? pixels, int x, int y) =>
		pixels == null ? "no snapshot" : Convert.ToHexString(pixels.AsSpan((y * 300 + x) * 4, 4));
}
