#nullable enable
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.Maui.ApplicationModel
{
	static class PlatformUtils
	{
		const int XdgMimeTimeoutMilliseconds = 2000;

		internal static bool IsMainThread =>
			GLib.Functions.MainContextDefault().IsOwner();

		internal static void BeginInvokeOnMainThread(Action action)
		{
			GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, () =>
			{
				action();
				return false;
			});
		}

		internal static Gtk.Application? GetApplication() =>
			Gio.Application.GetDefault() as Gtk.Application;

		internal static Gtk.Window? GetActiveWindow()
		{
			var window = GetApplication()?.GetActiveWindow();
			if (window is not null)
				return window;

			var toplevels = Gtk.Window.GetToplevels();
			var count = toplevels.GetNItems();
			for (uint i = 0; i < count; i++)
			{
				if (toplevels.GetObject(i) is Gtk.Window candidate && candidate.IsActive)
					return candidate;
			}

			return count > 0 ? toplevels.GetObject(0) as Gtk.Window : null;
		}

		internal static bool TryStartXdgOpen(string argument)
		{
			try
			{
				var psi = new ProcessStartInfo("xdg-open")
				{
					UseShellExecute = false,
					RedirectStandardOutput = true,
					RedirectStandardError = true
				};
				psi.ArgumentList.Add(argument);
				using var process = Process.Start(psi);
				return process is not null;
			}
			catch
			{
				return false;
			}
		}

		internal static void LaunchXdgOpen(string uri)
		{
			if (string.IsNullOrWhiteSpace(uri))
				throw new ArgumentException("A URI is required.", nameof(uri));

			using var process = Process.Start(new ProcessStartInfo
			{
				FileName = "xdg-open",
				ArgumentList = { uri },
				UseShellExecute = false,
				RedirectStandardError = true
			}) ?? throw new InvalidOperationException("Could not start xdg-open.");

			var stderr = process.StandardError.ReadToEndAsync();

			// Still running after the timeout: a handler has taken over, treat as handed off
			if (!process.WaitForExit(TimeSpan.FromSeconds(2)))
				return;

			if (process.ExitCode != 0)
			{
				// A handler that inherited stderr can keep the pipe open, so don't wait for it forever
				var detail = stderr.Wait(TimeSpan.FromMilliseconds(500)) ? stderr.Result.Trim() : string.Empty;
				throw new InvalidOperationException(
					$"xdg-open failed with exit code {process.ExitCode} ({DescribeXdgOpenExitCode(process.ExitCode)}): {detail}");
			}
		}

		static string DescribeXdgOpenExitCode(int code) => code switch
		{
			1 => "bad syntax",
			2 => "file not found",
			3 => "required tool missing",
			4 => "action failed",
			_ => "unknown error"
		};

		internal static bool HasMimeHandler(string mimeType)
		{
			if (mimeType is "sms" or "tel" or "mailto")
				mimeType = $"x-scheme-handler/{mimeType}";

			try
			{
				using var process = new Process
				{
					StartInfo = new ProcessStartInfo
					{
						FileName = "xdg-mime",
						ArgumentList = { "query", "default", mimeType },
						RedirectStandardOutput = true,
						RedirectStandardError = true,
						UseShellExecute = false,
						CreateNoWindow = true
					}
				};

				if (!process.Start())
					return false;

				var output = process.StandardOutput.ReadToEndAsync();
				if (!process.WaitForExit(XdgMimeTimeoutMilliseconds))
				{
					try
					{
						process.Kill(entireProcessTree: true);
					}
					catch
					{
					}
					return false;
				}

				return process.ExitCode == 0 && !string.IsNullOrWhiteSpace(output.Result);
			}
			catch
			{
				return false;
			}
		}

		internal static bool CommandExists(string command)
		{
			var path = Environment.GetEnvironmentVariable("PATH");
			if (string.IsNullOrEmpty(path))
				return false;

			foreach (var dir in path.Split(':', StringSplitOptions.RemoveEmptyEntries))
			{
				if (System.IO.File.Exists(System.IO.Path.Combine(dir, command)))
					return true;
			}

			return false;
		}

		internal static Task<T> InvokeOnMainThreadAsync<T>(Func<T> func)
		{
			if (IsMainThread)
			{
				try
				{
					return Task.FromResult(func());
				}
				catch (Exception ex)
				{
					return Task.FromException<T>(ex);
				}
			}

			var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
			BeginInvokeOnMainThread(() =>
			{
				try
				{
					tcs.TrySetResult(func());
				}
				catch (Exception ex)
				{
					tcs.TrySetException(ex);
				}
			});
			return tcs.Task;
		}

		internal static Task<T> InvokeOnMainThreadAsync<T>(Func<Task<T>> func)
		{
			var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

			async void Run()
			{
				try
				{
					tcs.TrySetResult(await func().ConfigureAwait(false));
				}
				catch (OperationCanceledException ex)
				{
					tcs.TrySetCanceled(ex.CancellationToken);
				}
				catch (Exception ex)
				{
					tcs.TrySetException(ex);
				}
			}

			if (IsMainThread)
				Run();
			else
				BeginInvokeOnMainThread(Run);

			return tcs.Task;
		}

		internal static string GetXdgDirectory(string variable, string fallbackRelativeToHome)
		{
			var value = Environment.GetEnvironmentVariable(variable);
			if (!string.IsNullOrWhiteSpace(value) && System.IO.Path.IsPathRooted(value))
				return value;

			var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			return System.IO.Path.Combine(home, fallbackRelativeToHome);
		}

		internal static CancellationTokenSource LinkWithTimeout(CancellationToken token, TimeSpan timeout)
		{
			var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
			if (timeout > TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
				cts.CancelAfter(timeout);
			return cts;
		}
	}
}
