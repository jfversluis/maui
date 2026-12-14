using System.Diagnostics;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class TabbedPageAppearanceTests
{
	[GtkRuntimeFact]
	public void BarBackground_PaintsTheTabStrip()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var tabbedPage = new TabbedPage { Children = { new ContentPage { Title = "One" }, new ContentPage { Title = "Two" } } };
		var notebook = (Gtk.Notebook)tabbedPage.ToPlatform(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			window.SetDefaultSize(400, 300);
			window.SetChild(notebook);
			window.Present();
			WaitUntil(() => notebook.GetAllocatedHeight() > 0);

			tabbedPage.BarBackground = new SolidColorBrush(Colors.Purple);
			var (b, g, r) = TabStripPixel(notebook);
			Assert.True(r == 0x80 && g == 0 && b == 0x80, $"Tab strip pixel was #{r:X2}{g:X2}{b:X2}, expected purple.");

			tabbedPage.BarBackground = null;
			tabbedPage.BarBackgroundColor = Colors.Green;
			(b, g, r) = TabStripPixel(notebook);
			Assert.True(r == 0 && g == 0x80 && b == 0, $"Tab strip pixel was #{r:X2}{g:X2}{b:X2}, expected green.");
		}
		finally
		{
			window.SetChild(null);
			tabbedPage.Handler?.DisconnectHandler();
			window.Destroy();
		}
	}

	static (byte B, byte G, byte R) TabStripPixel(Gtk.Notebook notebook)
	{
		Pump(TimeSpan.FromMilliseconds(100));
		int width = notebook.GetAllocatedWidth(), height = notebook.GetAllocatedHeight();
		using var paintable = Gtk.WidgetPaintable.New(notebook);
		using var snapshot = Gtk.Snapshot.New();
		paintable.Snapshot(snapshot, width, height);
		var bounds = Graphene.Rect.Alloc();
		bounds.Init(0, 0, width, height);
		using var texture = notebook.GetNative()!.GetRenderer()!.RenderTexture(snapshot.ToNode()!, bounds);
		var pixels = new byte[width * height * 4];
		GtkTestTexture.Download(texture, pixels, (nuint)(width * 4));
		// Past the last tab, inside the tab strip.
		var offset = (10 * width + width - 10) * 4;
		return (pixels[offset], pixels[offset + 1], pixels[offset + 2]);
	}

	static void Pump(TimeSpan duration)
	{
		var timer = Stopwatch.StartNew();
		while (timer.Elapsed < duration)
		{
			while (GLib.MainContext.Default().Pending())
				GLib.MainContext.Default().Iteration(false);
			Thread.Sleep(10);
		}
	}

	static void WaitUntil(Func<bool> condition)
	{
		var timeout = Stopwatch.StartNew();
		while (!condition() && timeout.Elapsed < TimeSpan.FromSeconds(10))
		{
			while (GLib.MainContext.Default().Pending())
				GLib.MainContext.Default().Iteration(false);
			Thread.Sleep(10);
		}
		Assert.True(condition(), "GTK did not reach the expected state before the timeout.");
	}
}
