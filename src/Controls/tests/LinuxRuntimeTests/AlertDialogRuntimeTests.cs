using System.Diagnostics;
using Microsoft.Maui.Hosting;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class AlertDialogRuntimeTests
{
	[GtkRuntimeFact]
	public void EscapeKey_DismissesDialogsWithTheCancelResult()
	{
		var app = new AlertTestHost();
		app.Run([]);
		Assert.Null(app.Failure);
		Assert.True(app.Completed);
	}

	sealed class AlertTestHost : RuntimeTestApplication
	{
		public Exception? Failure { get; set; }
		public bool Completed { get; set; }
		protected override string ApplicationId => $"com.maui.tests.alerts.p{Environment.ProcessId}";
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
			var page = window.Page!;
			try
			{
				var sheetTitle = $"Send to p{Environment.ProcessId}";
				var sheet = page.DisplayActionSheetAsync(sheetTitle, "Cancel", "Delete", "Email");
				await PressEscape(sheetTitle);
				Assert.Equal("Cancel", await WithTimeout(sheet, "action sheet"));

				var alertTitle = $"Question p{Environment.ProcessId}";
				var alert = page.DisplayAlertAsync(alertTitle, "Play a game?", "Yes", "No");
				await PressEscape(alertTitle);
				Assert.False(await WithTimeout(alert, "alert"));

				var promptTitle = $"Prompt p{Environment.ProcessId}";
				var prompt = page.DisplayPromptAsync(promptTitle, "Name?", initialValue: "typed");
				await PressEscape(promptTitle);
				Assert.Null(await WithTimeout(prompt, "prompt"));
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

		static async Task PressEscape(string windowTitle)
		{
			var deadline = DateTime.UtcNow.AddSeconds(5);
			while (FindActiveDialog(windowTitle) is null)
			{
				Assert.True(DateTime.UtcNow < deadline, $"The '{windowTitle}' dialog never became active.");
				await Task.Delay(16);
			}

			// A real key press through the X server to the focused dialog, as a user would send it.
			using var xdotool = Process.Start(new ProcessStartInfo("xdotool", ["key", "Escape"])
			{
				RedirectStandardOutput = true,
				RedirectStandardError = true,
			})!;
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await xdotool.WaitForExitAsync(timeout.Token);
			Assert.True(xdotool.ExitCode == 0, $"xdotool failed: {await xdotool.StandardError.ReadToEndAsync()}");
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

		static async Task<T> WithTimeout<T>(Task<T> task, string what)
		{
			var finished = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(5)));
			Assert.True(finished == task, $"The {what} was not dismissed by Escape.");
			return await task;
		}
	}

	public sealed class TestApplication : Application
	{
		protected override Window CreateWindow(IActivationState? activationState) =>
			new(new ContentPage { Content = new Label { Text = "alerts" } });
	}

	sealed class GtkTestSynchronizationContext : SynchronizationContext
	{
		public override void Post(SendOrPostCallback callback, object? state) =>
			GLib.Functions.IdleAdd(0, () => { callback(state); return false; });
	}
}
