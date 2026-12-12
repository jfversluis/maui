using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;
using static Microsoft.Maui.Controls.LinuxRuntimeTests.GtkSignalAssertions;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class GtkSignalLifetimeTests
{
	[GtkRuntimeFact]
	public void Signals_SurviveCollection_AndDisconnectBeforeNativeTeardown()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<TestApplication>().Build();
		var context = new MauiContext(app.Services);
		using var window = Gtk.Window.New();
		using var box = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
		window.SetChild(box);
		window.Present();
		try
		{
			for (var batch = 0; batch < 20; batch++)
			{
				ConnectAndRetireViews(context, box);
				var collect = Task.Run(() =>
				{
					GC.Collect();
					GC.WaitForPendingFinalizers();
				});
				var timeout = Stopwatch.StartNew();
				while (!collect.IsCompleted && timeout.Elapsed < TimeSpan.FromSeconds(10))
					GtkTestMainLoop.Iterate();
				Assert.True(collect.IsCompleted, "Signal-owner finalizers did not complete.");
				collect.GetAwaiter().GetResult();
				while (GtkTestMainLoop.Iterate() && timeout.Elapsed < TimeSpan.FromSeconds(10))
				{ }
				Assert.True(timeout.Elapsed < TimeSpan.FromSeconds(10), "GTK teardown did not drain.");
			}
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	static void ConnectAndRetireViews(MauiContext context, Gtk.Box box)
	{
		for (var i = 0; i < 20; i++)
		{
			var button = new Button { Text = "Signal lifetime" };
			var clicked = 0;
			button.Clicked += (_, _) => clicked++;
			using var native = (Gtk.Button)button.ToPlatform(context);
			var handler = button.Handler!;
			box.Append(native);
			try
			{
				GC.Collect();
				// SAFETY: The using declaration retains a live button; clicked has no signal arguments.
				unsafe { g_signal_emit_by_name(native.Handle.DangerousGetHandle(), "clicked"); }
				Assert.Equal(1, clicked);
				var signal = GObject.Functions.SignalLookup("clicked", Gtk.Button.GetGType());
				Assert.True(GObject.Functions.SignalHasHandlerPending(native, signal, 0, true));

				handler.DisconnectHandler();
				Assert.False(GObject.Functions.SignalHasHandlerPending(native, signal, 0, true));
				// SAFETY: Only the handler was disconnected; the native button remains owned here.
				unsafe { g_signal_emit_by_name(native.Handle.DangerousGetHandle(), "clicked"); }
				Assert.Equal(1, clicked);
			}
			finally
			{
				box.Remove(native);
				handler.DisconnectHandler();
			}

			var layout = new VerticalStackLayout();
			using var panel = (LayoutPanel)layout.ToPlatform(context);
			using var controllers = panel.ObserveControllers();
			var ownedControllers = Enumerable.Range(0, (int)controllers.GetNItems())
				.Select(index => controllers.GetObject((uint)index))
				.OfType<Gtk.EventController>()
				.Where(HasVisualStateSignals)
				.ToArray();
			// Handlers own only the focus controller; PointerOver uses the cross-platform PointerGestureRecognizer.
			Assert.IsType<Gtk.EventControllerFocus>(Assert.Single(ownedControllers));
			box.Append(panel);
			var layoutHandler = layout.Handler!;
			try
			{
				GC.Collect();
				layoutHandler.DisconnectHandler();
				Assert.All(ownedControllers, controller =>
				{
					Assert.Null(controller.GetWidget());
					Assert.False(HasVisualStateSignals(controller));
				});
			}
			finally
			{
				box.Remove(panel);
				layoutHandler.DisconnectHandler();
				foreach (var controller in ownedControllers)
					controller.Dispose();
			}
		}
	}

	public sealed class TestApplication : Application;

	/// <safety>Pass a live GtkButton and only its parameterless clicked signal.</safety>
	[DllImport("libgobject-2.0.so.0", CharSet = CharSet.Ansi)]
	static unsafe extern void g_signal_emit_by_name(IntPtr instance, string detailedSignal);
}
