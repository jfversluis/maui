using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class EditorPlaceholderTests
{
	[GtkRuntimeFact]
	public void Placeholder_ShowsOnlyWhileEmpty_InPlaceholderColor()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var editor = new Editor { Placeholder = "Write here", PlaceholderColor = Colors.Blue };
		var native = (Gtk.TextView)editor.ToPlatform(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		window.SetChild(native);
		window.Present();
		try
		{
			var label = FindLabel(native);
			Assert.NotNull(label);
			Assert.Equal("Write here", label.GetText());
			Assert.True(label.GetVisible());
			Assert.False(label.GetCanTarget());
			label.GetColor(out var color);
			Assert.True(color.Blue > 0.95 && color.Red < 0.05 && color.Green < 0.05,
				$"Placeholder color was {color.Red:F2},{color.Green:F2},{color.Blue:F2}.");

			editor.Text = "typed";
			Assert.False(label.GetVisible());

			native.GetBuffer().SetText(string.Empty, -1);
			GtkTestMainLoop.Iterate();
			Assert.True(label.GetVisible());

			editor.Placeholder = null;
			Assert.False(label.GetVisible());
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			editor.Handler?.DisconnectHandler();
		}
	}

	static Gtk.Label? FindLabel(Gtk.Widget widget)
	{
		for (var child = widget.GetFirstChild(); child is not null; child = child.GetNextSibling())
		{
			if (child is Gtk.Label label)
				return label;
			if (FindLabel(child) is { } match)
				return match;
		}
		return null;
	}
}
