using System.Diagnostics;
using Microsoft.Maui.Hosting;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class PickerDialogRuntimeTests
{
	[GtkRuntimeFact]
	public void EscapeCancelsAndEnterAcceptsThePickerDialogs()
	{
		var app = new PickerDialogTestHost();
		app.Run([]);
		Assert.Null(app.Failure);
		Assert.True(app.Completed);
	}

	sealed class PickerDialogTestHost : RuntimeTestApplication
	{
		public Exception? Failure { get; set; }
		public bool Completed { get; set; }
		protected override string ApplicationId => $"com.maui.tests.pickerdialogs.p{Environment.ProcessId}";
		protected override MauiAppBuilder CreateMauiAppBuilder() => MauiApp.CreateBuilder().UseMauiApp<TestApplication>();

		protected override void OnStarted()
		{
			GLib.Functions.IdleAdd(0, () =>
			{
				RunAssertions();
				return false;
			});
		}

		async void RunAssertions()
		{
			var previousContext = SynchronizationContext.Current;
			SynchronizationContext.SetSynchronizationContext(new GtkTestSynchronizationContext());
			var window = ((TestApplication)Application).Windows[0];
			var app = (TestApplication)Application;
			try
			{
				app.TimePicker.IsOpen = true;
				await WaitForActiveDialog("Select Time");
				await XDoTool("key", "Escape");
				await WaitUntil(() => !app.TimePicker.IsOpen, "Escape did not close the time dialog.");
				Assert.Equal(new TimeSpan(4, 15, 0), app.TimePicker.Time);

				app.TimePicker.IsOpen = true;
				await WaitForActiveDialog("Select Time");
				// The hours spin button has focus; type a new hour and accept with Enter.
				await XDoTool("key", "ctrl+a");
				await XDoTool("type", "7");
				await XDoTool("key", "Return");
				await WaitUntil(() => !app.TimePicker.IsOpen, "Enter did not close the time dialog.");
				Assert.Equal(new TimeSpan(7, 15, 0), app.TimePicker.Time);

				var date = app.DatePicker.Date;
				app.DatePicker.IsOpen = true;
				await WaitForActiveDialog("Select Date");
				await XDoTool("key", "Escape");
				await WaitUntil(() => !app.DatePicker.IsOpen, "Escape did not close the date dialog.");
				Assert.Equal(date, app.DatePicker.Date);
				Completed = true;
			}
			catch (Exception ex)
			{
				Failure = ex;
				Console.WriteLine(ex);
			}
			finally
			{
				SynchronizationContext.SetSynchronizationContext(previousContext);
				((Gtk.Window)window.Handler!.PlatformView!).Close();
			}
		}

		static async Task WaitForActiveDialog(string title)
		{
			await WaitUntil(() => FindActiveDialog(title) is not null, $"The '{title}' dialog never became active.");
		}

		static async Task WaitUntil(Func<bool> condition, string message)
		{
			var deadline = DateTime.UtcNow.AddSeconds(5);
			while (!condition())
			{
				Assert.True(DateTime.UtcNow < deadline, message);
				await Task.Delay(16);
			}
		}

		// Real input through the X server to the focused dialog, as a user would send it.
		static async Task XDoTool(params string[] args)
		{
			using var xdotool = Process.Start(new ProcessStartInfo("xdotool", args)
			{
				RedirectStandardOutput = true,
				RedirectStandardError = true,
			})!;
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await xdotool.WaitForExitAsync(timeout.Token);
			Assert.True(xdotool.ExitCode == 0, $"xdotool failed: {await xdotool.StandardError.ReadToEndAsync()}");
			await Task.Delay(100);
		}

		static Gtk.Window? FindActiveDialog(string title)
		{
			var toplevels = Gtk.Window.GetToplevels();
			for (uint i = 0; i < toplevels.GetNItems(); i++)
			{
				if (toplevels.GetObject(i) is Gtk.Window window && window.GetTitle() == title && window.GetMapped() && window.IsActive)
					return window;
			}

			return null;
		}
	}

	public sealed class TestApplication : Application
	{
		public TimePicker TimePicker { get; } = new() { Time = new TimeSpan(4, 15, 0) };
		public DatePicker DatePicker { get; } = new() { Date = new DateTime(2024, 5, 17) };

		protected override Window CreateWindow(IActivationState? activationState) =>
			new(new ContentPage { Content = new VerticalStackLayout { TimePicker, DatePicker } });
	}

	sealed class GtkTestSynchronizationContext : SynchronizationContext
	{
		public override void Post(SendOrPostCallback callback, object? state) =>
			GLib.Functions.IdleAdd(0, () => { callback(state); return false; });
	}
}
