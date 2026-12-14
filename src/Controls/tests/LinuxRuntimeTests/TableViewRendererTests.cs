using System.Diagnostics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Handlers.Compatibility;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Xunit;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

#pragma warning disable CS0618 // TableView and its cells are obsolete
[Collection("GTK runtime")]
public class TableViewRendererTests
{
	[GtkRuntimeFact]
	public void UnboundedHeight_MeasuresAllRowsAfterArrange()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var section = new TableSection("Section");
		for (var i = 0; i < 5; i++)
			section.Add(new TextCell { Text = $"Row {i}", Detail = "Detail" });
		var tableView = new TableView(new TableRoot { section });
		var handler = new TableViewRenderer();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(tableView);
			window.SetDefaultSize(400, 600);
			window.SetChild(handler.PlatformView);
			window.Present();
			WaitUntil(() => handler.PlatformView.GetAllocatedHeight() > 0);

			// A previous arrange sets the frame Height; it must not be mistaken for a HeightRequest.
			tableView.Layout(new Rect(0, 0, 400, 46));
			var desired = handler.GetDesiredSize(400, double.PositiveInfinity);
			Assert.True(desired.Height > 5 * 30, $"TableView measured {desired.Height} high in an unbounded stack.");

			tableView.HeightRequest = 80;
			Assert.Equal(80, handler.GetDesiredSize(400, double.PositiveInfinity).Height);
		}
		finally
		{
			window.SetChild(null);
			((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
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
#pragma warning restore CS0618
