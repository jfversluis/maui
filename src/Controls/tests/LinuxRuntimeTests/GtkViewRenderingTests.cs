using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;
using Xunit;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class GtkViewRenderingTests(ITestOutputHelper output)
{
	[GtkRuntimeFact]
	public void ScrollView_WithoutVerticalScrolling_ReportsContentHeight()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		// Fill content would stretch to the viewport height, as on the other platforms.
		var content = new BoxView { Color = Colors.Red, WidthRequest = 600, HeightRequest = 120, VerticalOptions = LayoutOptions.Start };
		var scrollView = new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = content };
		scrollView.ToPlatform(new MauiContext(app.Services));
		try
		{
			Assert.Equal(120, scrollView.Handler!.GetDesiredSize(400, 1000).Height, 1);
			Assert.Equal(90, scrollView.Handler.GetDesiredSize(400, 90).Height, 1);

			scrollView.Orientation = ScrollOrientation.Neither;
			Assert.Equal(120, scrollView.Handler.GetDesiredSize(400, 1000).Height, 1);

			// A vertical ScrollView reports its content height, limited by the available height.
			scrollView.Orientation = ScrollOrientation.Vertical;
			Assert.Equal(120, scrollView.Handler.GetDesiredSize(400, 1000).Height, 1);
			Assert.Equal(90, scrollView.Handler.GetDesiredSize(400, 90).Height, 1);
		}
		finally
		{
			scrollView.Handler?.DisconnectHandler();
			content.Handler?.DisconnectHandler();
		}
	}

	[GtkRuntimeFact]
	public void BoxView_WithoutColor_ShowsBackgroundBrush()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var boxView = new BoxView
		{
			Background = new SolidColorBrush(Colors.Red),
			WidthRequest = 100,
			HeightRequest = 80,
		};
		var widget = (Gtk.Widget)boxView.ToPlatform(new MauiContext(app.Services));
		using var root = Gtk.Fixed.New();
		using var background = Gtk.DrawingArea.New();
		background.SetContentWidth(200);
		background.SetContentHeight(150);
		background.SetDrawFunc((area, cr, width, height) =>
		{
			cr.SetSourceRgba(1, 1, 1, 1);
			cr.Rectangle(0, 0, width, height);
			cr.Fill();
		});
		root.Put(background, 0, 0);
		root.Put(widget, 50, 40);
		using var window = Gtk.Window.New();
		window.SetChild(root);
		window.SetDefaultSize(200, 150);
		((IView)boxView).Measure(100, 80);
		boxView.Handler!.PlatformArrange(new Rect(0, 0, 100, 80));
		// Only a MAUI layout panel positions and sizes its children, so size the widget the way an embedding GTK container would.
		widget.SetSizeRequest(100, 80);
		window.Present();

		try
		{
			AssertCenterPixel("background-brush", IsRed);
			boxView.Color = Colors.Blue;
			AssertCenterPixel("color", IsBlue);
			boxView.Color = null;
			AssertCenterPixel("background-brush-after-clearing-color", IsRed);
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			boxView.Handler?.DisconnectHandler();
			root.Remove(widget);
			widget.Dispose();
		}

		void AssertCenterPixel(string phase, Func<byte[], int, int, int, bool> expected)
		{
			const int width = 200, height = 150, x = 100, y = 80;
			var timer = Stopwatch.StartNew();
			using var paintable = Gtk.WidgetPaintable.New(root);
			var bounds = Graphene.Rect.Alloc();
			bounds.Init(0, 0, width, height);
			byte[]? pixels = null;
			var matches = false;
			while (!matches && timer.Elapsed < TimeSpan.FromSeconds(5))
			{
				GtkTestMainLoop.Iterate();
				using var snapshot = Gtk.Snapshot.New();
				paintable.Snapshot(snapshot, width, height);
				var node = snapshot.ToNode();
				var renderer = root.GetNative()?.GetRenderer();
				if (node != null && renderer != null)
				{
					using var texture = renderer.RenderTexture(node, bounds);
					if (texture.GetWidth() == width && texture.GetHeight() == height)
					{
						pixels = new byte[width * height * 4];
						GtkTestTexture.Download(texture, pixels, (nuint)(width * 4));
						matches = expected(pixels, width, x, y);
						if (matches || timer.Elapsed > TimeSpan.FromSeconds(4.5))
							SaveArtifact(texture, $"boxview-{phase}.png");
					}
				}
				Thread.Sleep(1);
			}

			var pixel = pixels == null ? "no snapshot" : Convert.ToHexString(pixels.AsSpan((y * width + x) * 4, 4));
			output.WriteLine($"{phase}: center={pixel}");
			Assert.True(matches, $"BoxView did not paint the expected color during {phase}; center={pixel}.");
		}
	}

	[GtkRuntimeFact]
	public void RunningActivityIndicator_KeepsBackgroundUnrotated_WhileIconSpins()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		const int width = 240, height = 40;
		var indicator = new ActivityIndicator { IsRunning = true, BackgroundColor = Colors.Yellow, Color = Colors.Black };
		var widget = (Gtk.Widget)indicator.ToPlatform(new MauiContext(app.Services));
		using var root = Gtk.Fixed.New();
		root.Put(widget, 0, 0);
		using var window = Gtk.Window.New();
		window.SetChild(root);
		window.SetDefaultSize(width, height);
		((IView)indicator).Measure(width, height);
		indicator.Handler!.PlatformArrange(new Rect(0, 0, width, height));
		// Only a MAUI layout panel positions and sizes its children, so size the widget the way an embedding GTK container would.
		widget.SetSizeRequest(width, height);
		window.Present();

		try
		{
			using var paintable = Gtk.WidgetPaintable.New(root);
			var bounds = Graphene.Rect.Alloc();
			bounds.Init(0, 0, width, height);
			var frames = new HashSet<string>();
			var rotatedFrames = 0;
			var samples = 0;
			var timer = Stopwatch.StartNew();
			while (timer.Elapsed < TimeSpan.FromSeconds(1.5))
			{
				GtkTestMainLoop.Iterate();
				using var snapshot = Gtk.Snapshot.New();
				paintable.Snapshot(snapshot, width, height);
				var node = snapshot.ToNode();
				var renderer = root.GetNative()?.GetRenderer();
				if (node is null || renderer is null)
					continue;
				using var texture = renderer.RenderTexture(node, bounds);
				if (texture.GetWidth() != width || texture.GetHeight() != height)
					continue;
				var pixels = new byte[width * height * 4];
				GtkTestTexture.Download(texture, pixels, (nuint)(width * 4));
				if (!IsYellow(pixels, width, 2, 2) || !IsYellow(pixels, width, width - 3, height - 3) ||
					!IsYellow(pixels, width, 2, height - 3) || !IsYellow(pixels, width, width - 3, 2))
				{
					if (rotatedFrames++ == 0)
						SaveArtifact(texture, "activityindicator-rotated-background.png");
				}
				var iconRows = Enumerable.Range(height / 2 - 8, 16)
					.Select(y => Convert.ToHexString(pixels, (y * width + width / 2 - 8) * 4, 16 * 4));
				frames.Add(string.Concat(iconRows));
				samples++;
				Thread.Sleep(20);
			}

			output.WriteLine($"samples={samples}, distinct icon frames={frames.Count}, rotated background frames={rotatedFrames}");
			Assert.True(samples >= 10, $"Only {samples} frames were rendered.");
			Assert.Equal(0, rotatedFrames);
			Assert.True(frames.Count > 1, "The running ActivityIndicator icon did not animate.");
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			indicator.Handler?.DisconnectHandler();
			root.Remove(widget);
			widget.Dispose();
		}

		static bool IsYellow(byte[] pixels, int width, int x, int y)
		{
			var offset = (y * width + x) * 4;
			return pixels[offset] < 40 && pixels[offset + 1] > 215 && pixels[offset + 2] > 215 && pixels[offset + 3] > 240;
		}
	}

	[GtkRuntimeFact]
	public void LetterSpacingAndBorderWidth_ParseInCultureWithCommaDecimalsAndUnicodeMinus()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var context = new MauiContext(app.Services);
		var culture = (CultureInfo)CultureInfo.GetCultureInfo("sv-SE").Clone();
		culture.NumberFormat.NumberDecimalSeparator = ",";
		culture.NumberFormat.NegativeSign = "\u2212";
		var previous = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = culture;
		var label = new Label { Text = "Label", CharacterSpacing = -0.5 };
		var button = new Button { Text = "Button", CharacterSpacing = 1.5, BorderWidth = 2.5 };
		var imageButton = new ImageButton { BorderColor = Colors.Red, BorderWidth = 1.5 };
		try
		{
			label.ToPlatform(context);
			button.ToPlatform(context);
			imageButton.ToPlatform(context);

			// GTK drops declarations it can't parse, so the serialized provider shows what GTK accepted.
			var labelCss = ParsedCss(label.Handler!);
			var buttonCss = ParsedCss(button.Handler!);
			var imageButtonCss = ParsedCss(imageButton.Handler!);
			output.WriteLine($"Label:\n{labelCss}\nButton:\n{buttonCss}\nImageButton:\n{imageButtonCss}");
			Assert.Contains("letter-spacing: -0.5px", labelCss, StringComparison.Ordinal);
			Assert.Contains("letter-spacing: 1.5px", buttonCss, StringComparison.Ordinal);
			Assert.Contains("border-top-width: 2.5px", buttonCss, StringComparison.Ordinal);
			Assert.Contains("border-top-width: 1.5px", imageButtonCss, StringComparison.Ordinal);
		}
		finally
		{
			CultureInfo.CurrentCulture = previous;
			label.Handler?.DisconnectHandler();
			button.Handler?.DisconnectHandler();
			imageButton.Handler?.DisconnectHandler();
		}
	}

#pragma warning disable CS0618 // The gallery still uses Frame.
	[GtkRuntimeFact]
	public void Frame_BackgroundColorAndBrush_ProduceValidCss()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var frame = new Frame { BackgroundColor = Colors.Red };
		try
		{
			frame.ToPlatform(new MauiContext(app.Services));
			var colorCss = ParsedCss(frame.Handler!);
			frame.Background = new LinearGradientBrush(
				[new GradientStop(Colors.Red, 0), new GradientStop(Colors.Blue, 1)],
				new Point(0, 0), new Point(1, 0));
			var brushCss = ParsedCss(frame.Handler!);
			output.WriteLine($"Color:\n{colorCss}\nBrush:\n{brushCss}");
			Assert.Contains("background-color: rgb(255,0,0)", colorCss, StringComparison.Ordinal);
			Assert.Contains("linear-gradient(", brushCss, StringComparison.Ordinal);
		}
		finally
		{
			frame.Handler?.DisconnectHandler();
		}
	}
#pragma warning restore CS0618

	static void SaveArtifact(Gdk.Texture texture, string fileName)
	{
		var artifacts = Environment.GetEnvironmentVariable("GTK_TEST_ARTIFACTS");
		if (string.IsNullOrEmpty(artifacts))
			return;
		Directory.CreateDirectory(artifacts);
		Assert.True(texture.SaveToPng(Path.Combine(artifacts, fileName)));
	}

	static string ParsedCss(IElementHandler handler)
	{
		var states = typeof(WidgetCssExtensions).GetField("s_states", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
		var tryGetValue = states.GetType().GetMethod("TryGetValue")!;
		var css = new List<string>();
		Collect((Gtk.Widget)handler.PlatformView!);
		return string.Join("\n", css);

		void Collect(Gtk.Widget widget)
		{
			var args = new object?[] { widget, null };
			if ((bool)tryGetValue.Invoke(states, args)! &&
				args[1]!.GetType().GetField("Provider")!.GetValue(args[1]) is Gtk.CssProvider provider)
			{
				// SAFETY: The provider is held in the widget's CSS state throughout serialization.
				var serialized = unsafe (gtk_css_provider_to_string(provider.Handle.DangerousGetHandle()));
				try
				{
					// SAFETY: GTK returns a null-terminated UTF-8 allocation, released below.
					css.Add(unsafe (Marshal.PtrToStringUTF8(serialized)) ?? string.Empty);
				}
				finally
				{
					// SAFETY: Release GTK's transfer-full GLib allocation exactly once.
					unsafe { g_free(serialized); }
					GC.KeepAlive(provider);
				}
			}

			for (var child = widget.GetFirstChild(); child is not null; child = child.GetNextSibling())
				Collect(child);
		}
	}

	/// <safety>Pass a live CSS provider; release the returned GLib allocation.</safety>
	[DllImport("libgtk-4.so.1")]
	static unsafe extern IntPtr gtk_css_provider_to_string(IntPtr provider);

	/// <safety>Pass null or an owned GLib allocation that has not been freed.</safety>
	[DllImport("libglib-2.0.so.0")]
	static unsafe extern void g_free(IntPtr memory);

	// GDK downloads textures as BGRA on little-endian machines.
	static bool IsRed(byte[] pixels, int width, int x, int y)
	{
		int offset = (y * width + x) * 4;
		return pixels[offset + 2] > 240 && pixels[offset + 1] < 15 && pixels[offset] < 15 && pixels[offset + 3] > 240;
	}

	static bool IsBlue(byte[] pixels, int width, int x, int y)
	{
		int offset = (y * width + x) * 4;
		return pixels[offset] > 240 && pixels[offset + 1] < 15 && pixels[offset + 2] < 15 && pixels[offset + 3] > 240;
	}

}
