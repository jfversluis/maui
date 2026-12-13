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
			Assert.True(RendersBlue(native, name), $"{name} did not render its blue color.");
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			view.Handler?.DisconnectHandler();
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

	bool RendersBlue(Gtk.Widget widget, string name)
	{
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
					// GDK downloads textures as BGRA on little-endian machines.
					for (var i = 0; i < pixels.Length; i += 4)
					{
						if (pixels[i] > 230 && pixels[i + 1] < 25 && pixels[i + 2] < 25 && pixels[i + 3] > 230)
						{
							output.WriteLine($"{name}: blue pixel at {i / 4 % texture.GetWidth()},{i / 4 / texture.GetWidth()} in {width}x{height}");
							return true;
						}
					}
				}
			}
			Thread.Sleep(5);
		}
		return false;
	}
}
