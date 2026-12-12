#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;

namespace Microsoft.Maui.Media
{
	// Picking uses Gtk.FileDialog; capture records from the first V4L2 camera through gst-launch-1.0.
	partial class MediaPickerImplementation : IMediaPicker
	{
		public bool IsCaptureSupported => GStreamerCapture.DetectSupport().IsSupported;

		public Task<FileResult?> PickPhotoAsync(MediaPickerOptions? options = null) =>
			PickFileAsync(options?.Title ?? "Select Photo", "image/*");

		public Task<List<FileResult>> PickPhotosAsync(MediaPickerOptions? options = null) =>
			PickFilesAsync(options?.Title ?? "Select Photos", "image/*", options?.SelectionLimit ?? 0);

		public async Task<FileResult?> CapturePhotoAsync(MediaPickerOptions? options = null)
		{
			var path = await GStreamerCapture.CapturePhotoAsync(options?.Title).ConfigureAwait(false);
			return path is null ? null : new FileResult(path);
		}

		public Task<FileResult?> PickVideoAsync(MediaPickerOptions? options = null) =>
			PickFileAsync(options?.Title ?? "Select Video", "video/*");

		public Task<List<FileResult>> PickVideosAsync(MediaPickerOptions? options = null) =>
			PickFilesAsync(options?.Title ?? "Select Videos", "video/*", options?.SelectionLimit ?? 0);

		public async Task<FileResult?> CaptureVideoAsync(MediaPickerOptions? options = null)
		{
			var path = await GStreamerCapture.CaptureVideoAsync(options?.Title).ConfigureAwait(false);
			return path is null ? null : new FileResult(path);
		}

		static Gtk.FileDialog CreateDialog(string title, string mimeType)
		{
			var dialog = Gtk.FileDialog.New();
			dialog.SetTitle(title);
			dialog.SetModal(true);

			var filter = Gtk.FileFilter.New();
			filter.AddMimeType(mimeType);
			var filters = Gio.ListStore.New(Gtk.FileFilter.GetGType());
			filters.Append(filter);
			dialog.SetFilters(filters);
			dialog.SetDefaultFilter(filter);

			return dialog;
		}

		static Task<FileResult?> PickFileAsync(string title, string mimeType) =>
			PlatformUtils.InvokeOnMainThreadAsync(async () =>
			{
				var file = await GtkFileDialogHelper.OpenAsync(CreateDialog(title, mimeType), PlatformUtils.GetActiveWindow());
				var path = file?.GetPath();
				return path is null ? null : new FileResult(path);
			});

		static Task<List<FileResult>> PickFilesAsync(string title, string mimeType, int selectionLimit) =>
			PlatformUtils.InvokeOnMainThreadAsync(async () =>
			{
				var results = new List<FileResult>();
				var files = await GtkFileDialogHelper.OpenMultipleAsync(CreateDialog(title, mimeType), PlatformUtils.GetActiveWindow());
				if (files is null)
					return results;

				for (uint i = 0; i < files.GetNItems(); i++)
				{
					if (selectionLimit > 0 && results.Count >= selectionLimit)
						break;

					if (files.GetObject(i) is Gio.File file && file.GetPath() is string path)
						results.Add(new FileResult(path));
				}

				return results;
			});
	}

	static class GStreamerCapture
	{
		internal static readonly string[] RequiredPluginNames = { "v4l2src", "videoconvert", "jpegenc", "vp8enc", "webmmux" };
		static readonly Lazy<GStreamerSupport> ToolSupport = new(DetectToolSupport);
		static readonly SemaphoreSlim CaptureGate = new(1, 1);
		const int SignalInterrupt = 2;

		static Gtk.Window? activeCaptureDialog;

		internal static async Task<string?> CapturePhotoAsync(string? title)
		{
			var support = EnsureSupported();
			await CaptureGate.WaitAsync().ConfigureAwait(false);
			try
			{
				var outputPath = CreateTemporaryPath(".jpg");
				var process = StartGStreamer(support, CreatePhotoArguments(support.DevicePath!, outputPath));
				return await RunPhotoCaptureAsync(process, outputPath, title).ConfigureAwait(false);
			}
			finally
			{
				CaptureGate.Release();
			}
		}

		internal static async Task<string?> CaptureVideoAsync(string? title)
		{
			var support = EnsureSupported();
			await CaptureGate.WaitAsync().ConfigureAwait(false);
			try
			{
				var outputPath = CreateTemporaryPath(".webm");
				var process = StartGStreamer(support, CreateVideoArguments(support.DevicePath!, outputPath));
				return await RunVideoCaptureAsync(process, outputPath, title).ConfigureAwait(false);
			}
			finally
			{
				CaptureGate.Release();
			}
		}

		static GStreamerSupport EnsureSupported()
		{
			var support = DetectSupport();
			if (!support.IsSupported)
				throw new FeatureNotSupportedException(support.FailureReason);
			return support;
		}

		static async Task<string?> RunPhotoCaptureAsync(Process process, string outputPath, string? title)
		{
			try
			{
				using (process)
				using (var cancellation = new CancellationTokenSource())
				{
					var captureTask = WaitForSuccessfulExitAsync(process, cancellation.Token);
					var dialogTask = ShowCaptureDialogAsync(title ?? "Capture Photo", "Capturing a photo from the default camera.", primaryLabel: null);
					var completed = await Task.WhenAny(captureTask, dialogTask).ConfigureAwait(false);
					if (completed == dialogTask)
					{
						await dialogTask.ConfigureAwait(false);
						cancellation.Cancel();
						KillProcess(process);
						await IgnoreCancellationAsync(captureTask).ConfigureAwait(false);
						DeleteIfExists(outputPath);
						return null;
					}

					await captureTask.ConfigureAwait(false);
					await CloseCaptureDialogAsync().ConfigureAwait(false);
				}

				return ValidateOutput(outputPath, "photo");
			}
			catch
			{
				KillProcess(process);
				DeleteIfExists(outputPath);
				await CloseCaptureDialogAsync().ConfigureAwait(false);
				throw;
			}
		}

		static async Task<string?> RunVideoCaptureAsync(Process process, string outputPath, string? title)
		{
			try
			{
				using (process)
				{
					var errorTask = process.StandardError.ReadToEndAsync();
					var processExitTask = process.WaitForExitAsync();
					var dialogTask = ShowCaptureDialogAsync(title ?? "Capture Video", "Recording from the default camera.", "Stop Recording");
					var completed = await Task.WhenAny(dialogTask, processExitTask).ConfigureAwait(false);
					if (completed == processExitTask)
					{
						await processExitTask.ConfigureAwait(false);
						await CloseCaptureDialogAsync().ConfigureAwait(false);
						var earlyError = await errorTask.ConfigureAwait(false);
						throw new InvalidOperationException(process.ExitCode == 0
							? "GStreamer video capture ended before Stop was requested."
							: $"GStreamer video capture failed with exit code {process.ExitCode}: {earlyError.Trim()}");
					}

					var decision = await dialogTask.ConfigureAwait(false);
					if (decision == CaptureDecision.Cancel)
					{
						KillProcess(process);
						await process.WaitForExitAsync().ConfigureAwait(false);
						await errorTask.ConfigureAwait(false);
						DeleteIfExists(outputPath);
						return null;
					}

					// SIGINT with gst-launch -e sends EOS so the muxer finalizes the file.
					if (kill(process.Id, SignalInterrupt) != 0)
					{
						var errno = Marshal.GetLastPInvokeError();
						KillProcess(process);
						DeleteIfExists(outputPath);
						throw new InvalidOperationException($"GStreamer recording could not be stopped cleanly (errno {errno}).");
					}

					using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
					try
					{
						await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
					}
					catch (OperationCanceledException)
					{
						KillProcess(process);
						DeleteIfExists(outputPath);
						throw new TimeoutException("GStreamer did not finalize the video within 15 seconds.");
					}

					var error = await errorTask.ConfigureAwait(false);
					if (process.ExitCode != 0)
						throw new InvalidOperationException($"GStreamer video capture failed with exit code {process.ExitCode}: {error.Trim()}");
				}

				return ValidateOutput(outputPath, "video");
			}
			catch
			{
				KillProcess(process);
				DeleteIfExists(outputPath);
				throw;
			}
		}

		static Process StartGStreamer(GStreamerSupport support, IReadOnlyList<string> arguments)
		{
			var startInfo = new ProcessStartInfo(support.LaunchPath!)
			{
				UseShellExecute = false,
				RedirectStandardError = true,
			};
			foreach (var argument in arguments)
				startInfo.ArgumentList.Add(argument);

			return Process.Start(startInfo)
				?? throw new InvalidOperationException("GStreamer could not be started.");
		}

		internal static IReadOnlyList<string> CreatePhotoArguments(string devicePath, string outputPath) =>
			new[]
			{
				"-q",
				"v4l2src", $"device={devicePath}", "num-buffers=1",
				"!", "videoconvert",
				"!", "jpegenc",
				"!", "filesink", $"location={outputPath}",
			};

		internal static IReadOnlyList<string> CreateVideoArguments(string devicePath, string outputPath) =>
			new[]
			{
				"-q", "-e",
				"v4l2src", $"device={devicePath}",
				"!", "videoconvert",
				"!", "vp8enc", "deadline=1",
				"!", "webmmux",
				"!", "filesink", $"location={outputPath}",
			};

		static async Task WaitForSuccessfulExitAsync(Process process, CancellationToken cancellationToken)
		{
			var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
			await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
			var error = await errorTask.ConfigureAwait(false);
			if (process.ExitCode != 0)
				throw new InvalidOperationException($"GStreamer photo capture failed with exit code {process.ExitCode}: {error.Trim()}");
		}

		static Task<CaptureDecision> ShowCaptureDialogAsync(string title, string message, string? primaryLabel)
		{
			var completion = new TaskCompletionSource<CaptureDecision>(TaskCreationOptions.RunContinuationsAsynchronously);
			PlatformUtils.BeginInvokeOnMainThread(() =>
			{
				try
				{
					var parent = PlatformUtils.GetActiveWindow();
					var dialog = Gtk.Window.New();
					dialog.SetTitle(title);
					dialog.SetModal(true);
					dialog.SetResizable(false);
					dialog.SetDefaultSize(360, -1);
					if (parent is not null)
					{
						dialog.SetTransientFor(parent);
						if (parent.GetApplication() is { } application)
							dialog.SetApplication(application);
					}

					var box = Gtk.Box.New(Gtk.Orientation.Vertical, 12);
					box.SetMarginTop(20);
					box.SetMarginBottom(20);
					box.SetMarginStart(20);
					box.SetMarginEnd(20);
					box.Append(Gtk.Label.New(message));

					var buttons = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
					buttons.SetHalign(Gtk.Align.End);
					if (primaryLabel is not null)
					{
						var primary = Gtk.Button.NewWithLabel(primaryLabel);
						primary.OnClicked += (_, _) =>
						{
							completion.TrySetResult(CaptureDecision.Accept);
							dialog.Close();
						};
						buttons.Append(primary);
					}

					var cancel = Gtk.Button.NewWithLabel("Cancel");
					cancel.OnClicked += (_, _) =>
					{
						completion.TrySetResult(CaptureDecision.Cancel);
						dialog.Close();
					};
					buttons.Append(cancel);
					box.Append(buttons);
					dialog.SetChild(box);
					dialog.OnCloseRequest += (_, _) =>
					{
						completion.TrySetResult(CaptureDecision.Cancel);
						if (activeCaptureDialog == dialog)
							activeCaptureDialog = null;
						return false;
					};

					activeCaptureDialog = dialog;
					dialog.Present();
				}
				catch (Exception ex)
				{
					completion.TrySetException(ex);
				}
			});
			return completion.Task;
		}

		static Task CloseCaptureDialogAsync()
		{
			var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			PlatformUtils.BeginInvokeOnMainThread(() =>
			{
				var dialog = activeCaptureDialog;
				activeCaptureDialog = null;
				dialog?.Destroy();
				completion.TrySetResult();
			});
			return completion.Task;
		}

		internal static GStreamerSupport DetectSupport()
		{
			var support = ToolSupport.Value;
			if (support.LaunchPath is null)
				return support;

			var devicePath = FindVideoDevice();
			return devicePath is null
				? new GStreamerSupport(support.LaunchPath, null, "Linux camera capture requires an accessible V4L2 capture device under /dev/video*.")
				: support with { DevicePath = devicePath };
		}

		static GStreamerSupport DetectToolSupport()
		{
			var launchPath = FindExecutable("gst-launch-1.0");
			var inspectPath = FindExecutable("gst-inspect-1.0");
			if (launchPath is null || inspectPath is null)
				return new GStreamerSupport(null, null, "Linux camera capture requires gst-launch-1.0 and gst-inspect-1.0.");

			foreach (var plugin in RequiredPluginNames)
			{
				using var process = Process.Start(new ProcessStartInfo(inspectPath, plugin)
				{
					UseShellExecute = false,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
				});
				if (process is null)
					return new GStreamerSupport(null, null, $"GStreamer plugin inspection could not start for '{plugin}'.");

				process.BeginOutputReadLine();
				process.BeginErrorReadLine();
				if (!process.WaitForExit(5000))
				{
					KillProcess(process);
					return new GStreamerSupport(null, null, $"GStreamer plugin inspection timed out for '{plugin}'.");
				}

				if (process.ExitCode != 0)
					return new GStreamerSupport(null, null, $"The required GStreamer plugin '{plugin}' is unavailable.");
			}

			return new GStreamerSupport(launchPath, null, null);
		}

		static string? FindVideoDevice()
		{
			try
			{
				return Directory.Exists("/dev")
					? Directory.EnumerateFiles("/dev", "video*").Order(StringComparer.Ordinal).FirstOrDefault(V4l2DeviceProbe.CanCapture)
					: null;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				return null;
			}
		}

		static string? FindExecutable(string name)
		{
			var path = Environment.GetEnvironmentVariable("PATH");
			if (string.IsNullOrWhiteSpace(path))
				return null;

			foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
			{
				var candidate = Path.Combine(directory, name);
				if (File.Exists(candidate))
					return candidate;
			}

			return null;
		}

		static string CreateTemporaryPath(string extension) =>
			Path.Combine(FileSystem.CacheDirectory, $"capture-{Guid.NewGuid():N}{extension}");

		static string ValidateOutput(string path, string mediaKind)
		{
			if (!File.Exists(path) || new FileInfo(path).Length == 0)
			{
				DeleteIfExists(path);
				throw new InvalidOperationException($"GStreamer completed without producing a non-empty {mediaKind} file.");
			}

			return path;
		}

		static void KillProcess(Process process)
		{
			try
			{
				if (!process.HasExited)
					process.Kill(entireProcessTree: true);
			}
			catch (InvalidOperationException)
			{
			}
		}

		static async Task IgnoreCancellationAsync(Task task)
		{
			try
			{
				await task.ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
			}
		}

		static void DeleteIfExists(string path)
		{
			if (File.Exists(path))
				File.Delete(path);
		}

		[DllImport("libc", SetLastError = true)]
		static safe extern int kill(int processId, int signal);

		internal sealed record GStreamerSupport(string? LaunchPath, string? DevicePath, string? FailureReason)
		{
			public bool IsSupported => LaunchPath is not null && DevicePath is not null;
		}

		enum CaptureDecision
		{
			Accept,
			Cancel,
		}
	}

	static class V4l2DeviceProbe
	{
		const int OpenReadWrite = 2;
		const int OpenNonBlocking = 0x800;
		const int OpenCloseOnExec = 0x80000;
		const uint VideoQueryCapabilities = 0x80685600;

		internal static bool CanCapture(string path)
		{
			// Match v4l2src's read/write access without blocking or inheriting the descriptor.
			var descriptor = open(path, OpenReadWrite | OpenNonBlocking | OpenCloseOnExec);
			if (descriptor < 0)
				return false;

			try
			{
				// SAFETY: VIDIOC_QUERYCAP writes exactly the 104-byte v4l2_capability
				// represented by Capability; descriptor remains open until the finally block.
				return unsafe (ioctl(descriptor, VideoQueryCapabilities, out var capability)) == 0
					&& HasCaptureCapability(capability.Capabilities, capability.DeviceCapabilities);
			}
			finally
			{
				close(descriptor);
			}
		}

		internal static bool HasCaptureCapability(uint capabilities, uint deviceCapabilities)
		{
			const uint deviceCaps = 0x80000000;
			const uint videoCapture = 0x00000001;
			const uint videoCaptureMplane = 0x00001000;
			const uint streaming = 0x04000000;
			const uint readWrite = 0x01000000;

			var effective = (capabilities & deviceCaps) != 0 ? deviceCapabilities : capabilities;
			return (effective & (videoCapture | videoCaptureMplane)) != 0
				&& (effective & (streaming | readWrite)) != 0;
		}

		// Linux uapi/linux/videodev2.h: v4l2_capability is 104 bytes on x64 and arm64.
		[StructLayout(LayoutKind.Explicit, Size = 104)]
		struct Capability
		{
			[FieldOffset(84)] internal safe uint Capabilities;
			[FieldOffset(88)] internal safe uint DeviceCapabilities;
		}

		[DllImport("libc", SetLastError = true)]
		static safe extern int open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

		/// <safety>Use only VIDIOC_QUERYCAP, whose output ABI matches Capability's 104-byte layout.</safety>
		[DllImport("libc", SetLastError = true)]
		static unsafe extern int ioctl(int descriptor, nuint request, out Capability capability);

		[DllImport("libc")]
		static safe extern int close(int descriptor);
	}
}
