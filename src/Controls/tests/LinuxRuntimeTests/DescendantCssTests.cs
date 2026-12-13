using System.Diagnostics;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

/// <summary>
/// Colors that style internal GTK child nodes (placeholder, trough, slider) must reach those children.
/// </summary>
[Collection("GTK runtime")]
public class DescendantCssTests(ITestOutputHelper output)
{
	[GtkRuntimeTheory]
	[InlineData(false)]
	[InlineData(true)]
	public void EntryPlaceholderColor_StylesThePlaceholderLabel(bool colorBeforePlaceholder)
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var entry = colorBeforePlaceholder
			? new Entry { PlaceholderColor = Colors.Blue }
			: new Entry { Placeholder = "Placeholder", PlaceholderColor = Colors.Blue };
		var native = (Gtk.Widget)entry.ToPlatform(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		window.SetChild(native);
		window.Present();
		try
		{
			if (colorBeforePlaceholder)
				entry.Placeholder = "Placeholder";
			GtkTestMainLoop.Iterate();

			var placeholder = FindDescendant(native, "placeholder");
			Assert.NotNull(placeholder);
			placeholder.GetColor(out var color);
			output.WriteLine($"placeholder color {color.Red:F2},{color.Green:F2},{color.Blue:F2}");
			Assert.True(color.Blue > 0.95 && color.Red < 0.05 && color.Green < 0.05,
				$"Placeholder color was {color.Red:F2},{color.Green:F2},{color.Blue:F2}.");

			entry.PlaceholderColor = null;
			placeholder.GetColor(out color);
			Assert.False(color.Blue > 0.95 && color.Red < 0.05 && color.Green < 0.05, "Clearing PlaceholderColor kept the blue color.");
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			entry.Handler?.DisconnectHandler();
		}
	}

	public static IEnumerable<object[]> ColoredControls() =>
	[
		["switch-thumb", (Func<View>)(() => new Switch { ThumbColor = Colors.Blue })],
		["slider-thumb", (Func<View>)(() => new Slider { Value = 0.5, ThumbColor = Colors.Blue })],
		["slider-minimum-track", (Func<View>)(() => new Slider { Value = 1, MinimumTrackColor = Colors.Blue })],
		["slider-maximum-track", (Func<View>)(() => new Slider { Value = 0, MaximumTrackColor = Colors.Blue })],
		["progress", (Func<View>)(() => new ProgressBar { Progress = 1, ProgressColor = Colors.Blue })],
	];

	[GtkRuntimeTheory]
	[MemberData(nameof(ColoredControls))]
	public void InternalPartColor_IsRendered(string name, Func<View> create)
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var view = create();
		var native = (Gtk.Widget)view.ToPlatform(new MauiContext(app.Services));
		native.SetSizeRequest(200, -1);
		using var window = Gtk.Window.New();
		window.SetChild(native);
		window.Present();
		try
		{
			Assert.True(RendersBlue(native, name, out _), $"{name} did not render its blue color.");
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			view.Handler?.DisconnectHandler();
		}
	}

	[GtkRuntimeTheory]
	[InlineData(TextAlignment.Start)]
	[InlineData(TextAlignment.Center)]
	[InlineData(TextAlignment.End)]
	public void PickerHorizontalTextAlignment_MovesSelectedText(TextAlignment alignment)
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var picker = new Picker { TextColor = Colors.Blue, ItemsSource = new[] { "WWW" }, SelectedIndex = 0 };
		var native = (Gtk.Widget)picker.ToPlatform(new MauiContext(app.Services));
		native.SetSizeRequest(400, -1);
		using var window = Gtk.Window.New();
		window.SetChild(native);
		window.Present();
		try
		{
			// Alignment set after the selected item is shown must also move it.
			picker.HorizontalTextAlignment = alignment;
			Assert.True(RendersBlue(native, $"picker {alignment}", out var x), "The picker text was not rendered.");
			var position = x / native.GetWidth();
			output.WriteLine($"{alignment}: text centre at {position:P0} of the width");
			var (min, max) = alignment switch
			{
				TextAlignment.Start => (0.0, 0.3),
				TextAlignment.Center => (0.35, 0.65),
				_ => (0.65, 1.0),
			};
			Assert.InRange(position, min, max);
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			picker.Handler?.DisconnectHandler();
		}
	}

#pragma warning disable CS0612 // The gallery and existing apps still use Device.Styles.
	[GtkRuntimeFact]
	public void DeviceStyles_UseDistinctNamedSizes()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var mauiApp = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var application = new Application();
		Label title = new() { Style = Device.Styles.TitleStyle }, subtitle = new() { Style = Device.Styles.SubtitleStyle },
			body = new() { Style = Device.Styles.BodyStyle }, caption = new() { Style = Device.Styles.CaptionStyle };
		var page = new ContentPage { Content = new VerticalStackLayout { title, subtitle, body, caption } };
		page.Parent = application;

		output.WriteLine($"title {title.FontSize}, subtitle {subtitle.FontSize}, body {body.FontSize}, caption {caption.FontSize}");
		Assert.True(title.FontSize > subtitle.FontSize);
		Assert.True(subtitle.FontSize > body.FontSize);
		Assert.True(body.FontSize > caption.FontSize);
		Assert.Equal(FontAttributes.Bold, title.FontAttributes);
	}
#pragma warning restore CS0612

	static Gtk.Widget? FindDescendant(Gtk.Widget widget, string cssName)
	{
		for (var child = widget.GetFirstChild(); child is not null; child = child.GetNextSibling())
		{
			if (child.GetCssName() == cssName)
				return child;
			if (FindDescendant(child, cssName) is { } match)
				return match;
		}
		return null;
	}

	bool RendersBlue(Gtk.Widget widget, string name, out double meanX)
	{
		meanX = 0;
		var timer = Stopwatch.StartNew();
		while (timer.Elapsed < TimeSpan.FromSeconds(5))
		{
			GtkTestMainLoop.Iterate();
			int width = widget.GetWidth(), height = widget.GetHeight();
			var renderer = widget.GetNative()?.GetRenderer();
			if (width > 0 && height > 0 && renderer is not null)
			{
				using var paintable = Gtk.WidgetPaintable.New(widget);
				using var snapshot = Gtk.Snapshot.New();
				paintable.Snapshot(snapshot, width, height);
				if (snapshot.ToNode() is { } node)
				{
					var bounds = Graphene.Rect.Alloc();
					bounds.Init(0, 0, width, height);
					using var texture = renderer.RenderTexture(node, bounds);
					var pixels = new byte[texture.GetWidth() * texture.GetHeight() * 4];
					GtkTestTexture.Download(texture, pixels, (nuint)(texture.GetWidth() * 4));
					// GDK downloads premultiplied BGRA on little-endian machines. The cairo renderer
					// antialiases the 2px slider track, so accept partly covered blue pixels too.
					long count = 0, sumX = 0;
					for (var i = 0; i < pixels.Length; i += 4)
					{
						if (pixels[i + 3] > 150 && pixels[i] > pixels[i + 3] * 0.9 && pixels[i + 1] < pixels[i + 3] * 0.3 && pixels[i + 2] < pixels[i + 3] * 0.3)
						{
							count++;
							sumX += i / 4 % texture.GetWidth();
						}
					}
					if (count > 0)
					{
						meanX = (double)sumX / count;
						output.WriteLine($"{name}: {count} blue pixels, mean x {meanX:F0} in {width}x{height}");
						return true;
					}
				}
			}
			Thread.Sleep(5);
		}
		return false;
	}
}
