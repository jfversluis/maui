#if NET11_0_OR_GREATER
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public sealed class ButtonPressStateRuntimeTests
{
	[GtkRuntimeFact]
	public void Button_IsPressedWhileNativeButtonIsHeld() =>
		AssertPressedWhileHeld(new Button { Text = "Hold" });

	[GtkRuntimeFact]
	public void ImageButton_IsPressedWhileNativeButtonIsHeld() =>
		AssertPressedWhileHeld(new ImageButton());

	static void AssertPressedWhileHeld(View view)
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var context = GtkTestMainLoop.AcquireDefaultContext();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();

		var events = new List<string>();
		var native = (Gtk.Button)view.ToPlatform(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		window.SetChild(native);
		window.Present();
		try
		{
			switch (view)
			{
				case Button b:
					b.Pressed += (_, _) => events.Add("pressed");
					b.Clicked += (_, _) => events.Add("clicked");
					b.Released += (_, _) => events.Add("released");
					break;
				case ImageButton ib:
					ib.Pressed += (_, _) => events.Add("pressed");
					ib.Clicked += (_, _) => events.Add("clicked");
					ib.Released += (_, _) => events.Add("released");
					break;
			}

			native.SetStateFlags(Gtk.StateFlags.Active, false);
			Assert.Equal(["pressed"], events);
			Assert.True(IsPressed(view));

			native.UnsetStateFlags(Gtk.StateFlags.Active);
			Assert.Equal(["pressed", "released"], events);
			Assert.False(IsPressed(view));
			RunIdle();

			// Keyboard activation must raise each event exactly once, starting with Pressed.
			events.Clear();
			Assert.True(RunUntil(native.GetRealized, 2000), "The button was not realized.");
			Assert.True(native.Activate());
			Assert.True(RunUntil(() => events.Count == 3, 2000), string.Join(",", events));
			Assert.Equal("pressed", events[0]);
			Assert.Equal(["clicked", "pressed", "released"], events.Order());
			Assert.False(IsPressed(view));
		}
		finally
		{
			window.Destroy();
			view.Handler?.DisconnectHandler();
		}
	}

	static void RunIdle()
	{
		while (GtkTestMainLoop.Pending())
			GtkTestMainLoop.Iterate();
	}

	static bool RunUntil(Func<bool> condition, int timeoutMilliseconds)
	{
		var deadline = Environment.TickCount64 + timeoutMilliseconds;
		while (Environment.TickCount64 < deadline)
		{
			RunIdle();
			if (condition())
				return true;
			Thread.Sleep(5);
		}

		return condition();
	}

	static bool IsPressed(View view) => view switch
	{
		Button b => b.IsPressed,
		ImageButton ib => ib.IsPressed,
		_ => false,
	};
}
#endif
