using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Maui.Storage;

namespace Microsoft.Maui.ApplicationModel.DataTransfer
{
	partial class ShareImplementation : IShare
	{
		const string TempFilePrefix = "mauishare-";
		static readonly TimeSpan TempFileLifetime = TimeSpan.FromHours(1);

		Task PlatformRequestAsync(ShareTextRequest request)
		{
			if (!string.IsNullOrEmpty(request.Uri))
			{
				PlatformUtils.LaunchXdgOpen(request.Uri);
				return Task.CompletedTask;
			}

			return ShareTextAsFileAsync(request);
		}

		Task PlatformRequestAsync(ShareFileRequest request)
		{
			PlatformUtils.LaunchXdgOpen(request.File.FullPath);
			return Task.CompletedTask;
		}

		Task PlatformRequestAsync(ShareMultipleFilesRequest request)
		{
			foreach (var file in request.Files ?? Enumerable.Empty<ShareFile>())
				PlatformUtils.LaunchXdgOpen(file.FullPath);

			return Task.CompletedTask;
		}

		static async Task ShareTextAsFileAsync(ShareTextRequest request)
		{
			var path = Path.Combine(FileSystem.CacheDirectory, $"{TempFilePrefix}{Guid.NewGuid():N}.txt");

			var options = new FileStreamOptions
			{
				Mode = FileMode.CreateNew,
				Access = FileAccess.Write,
				Share = FileShare.None,
				Options = FileOptions.Asynchronous,
				UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
			};

			await using (var stream = new FileStream(path, options))
			await using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
			{
				if (!string.IsNullOrEmpty(request.Subject))
				{
					await writer.WriteLineAsync(request.Subject);
					await writer.WriteLineAsync();
				}
				await writer.WriteAsync(request.Text);
			}

			try
			{
				PlatformUtils.LaunchXdgOpen(path);
			}
			finally
			{
				_ = Task.Delay(TempFileLifetime).ContinueWith(_ => TryDelete(path), TaskScheduler.Default);
			}
		}

		static void TryDelete(string path)
		{
			try
			{
				File.Delete(path);
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
			}
		}
	}
}
