using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class SwitchLayoutTests
{
	[GtkRuntimeFact]
	public void FillArrangedSwitch_KeepsItsNaturalSizeAtTheStart()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var view = new Switch();
		var child = (Gtk.Widget)view.ToPlatform(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		using var panel = LayoutPanel.NewWithProperties([]);
		window.SetDefaultSize(500, 200);
		window.SetChild(panel);
		window.Present();

		try
		{
			panel.AddChild(child);
			panel.SetChildBounds(child, 10, 20, 400, 60);
			panel.QueueAllocate();
			var frames = 0;
			panel.AddTickCallback((_, _) => ++frames < 3);
			var deadline = DateTime.UtcNow.AddSeconds(5);
			while (frames < 3 && DateTime.UtcNow < deadline)
			{
				GtkTestMainLoop.Iterate();
				Thread.Sleep(10);
			}

			Assert.True(frames >= 3, "The panel was not laid out.");
			Assert.True(child.ComputeBounds(panel, out var allocation));
			child.Measure(Gtk.Orientation.Horizontal, -1, out _, out var naturalWidth, out _, out _);

			// Like the other platforms, the track keeps its natural size instead of stretching to the slot.
			Assert.Equal(naturalWidth, (int)allocation.GetWidth());
			Assert.Equal(10, (int)allocation.GetX());
			Assert.True(allocation.GetY() > 20 && allocation.GetY() + allocation.GetHeight() < 80,
				$"switch at y={allocation.GetY()} h={allocation.GetHeight()} is not centered in its 60px slot");
		}
		finally
		{
			panel.RemoveChild(child);
			window.Destroy();
			view.Handler?.DisconnectHandler();
		}
	}
}
