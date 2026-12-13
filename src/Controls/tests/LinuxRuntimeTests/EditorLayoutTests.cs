using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class EditorLayoutTests
{
	[GtkRuntimeFact]
	public void MultiLineEditor_StaysWithinItsArrangedHeight_AndScrollsItsContent()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var editor = new Editor { Text = "One\nTwo\nThree\nFour" };
		var native = (Gtk.TextView)editor.ToPlatform(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		using var panel = LayoutPanel.NewWithProperties([]);
		window.SetDefaultSize(500, 200);
		window.SetChild(panel);
		window.Present();

		try
		{
			panel.AddChild(native);
			panel.SetChildBounds(native, 10, 20, 300, 20);
			panel.QueueAllocate();
			Assert.True(RunFrames(panel, 3), "The panel was not laid out.");
			Assert.Equal(4, native.GetBuffer().GetLineCount());

			// The text view scrolls its own content to show the last line.
			native.GetBuffer().GetEndIter(out var last);
			Assert.True(native.ScrollToIter(last, 0, false, 0, 0));
			RunFrames(panel, 10);
			var adjustment = native.GetVadjustment();
			Assert.NotNull(adjustment);

			// Once all its lines are laid out, the editor must still not spill over the views arranged below it.
			Assert.True(native.ComputeBounds(panel, out var allocation));
			Assert.Equal(20, (int)allocation.GetY());
			Assert.Equal(20, (int)allocation.GetHeight());
			Assert.True(adjustment.GetValue() > 0, $"Expected the editor to scroll to the caret, but its offset is {adjustment.GetValue()}.");
		}
		finally
		{
			panel.RemoveChild(native);
			window.Destroy();
			editor.Handler?.DisconnectHandler();
		}
	}

	static bool RunFrames(Gtk.Widget widget, int count)
	{
		var frames = 0;
		widget.AddTickCallback((_, _) => ++frames < count);
		var deadline = DateTime.UtcNow.AddSeconds(5);
		while (frames < count && DateTime.UtcNow < deadline)
		{
			GtkTestMainLoop.Iterate();
			Thread.Sleep(10);
		}
		return frames >= count;
	}
}
