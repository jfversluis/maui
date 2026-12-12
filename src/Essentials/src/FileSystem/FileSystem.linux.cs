#nullable enable
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Storage
{
	partial class FileSystemImplementation : IFileSystem
	{
		string PlatformCacheDirectory
			=> EnsureAppDirectory("XDG_CACHE_HOME", ".cache");

		string PlatformAppDataDirectory
			=> EnsureAppDirectory("XDG_DATA_HOME", Path.Combine(".local", "share"));

		Task<Stream> PlatformOpenAppPackageFileAsync(string filename)
		{
			var file = FileSystemUtils.PlatformGetFullAppPackageFilePath(filename);
			return Task.FromResult((Stream)File.OpenRead(file));
		}

		Task<bool> PlatformAppPackageFileExistsAsync(string filename)
		{
			var file = FileSystemUtils.PlatformGetFullAppPackageFilePath(filename);
			return Task.FromResult(File.Exists(file));
		}

		static string EnsureAppDirectory(string xdgVariable, string fallbackRelativeToHome)
		{
			var root = PlatformUtils.GetXdgDirectory(xdgVariable, fallbackRelativeToHome);
			var path = Path.Combine(root, AppInfoImplementation.GetDefaultPackageName());
			Directory.CreateDirectory(path);
			return path;
		}
	}

	static partial class FileSystemUtils
	{
		public static string PlatformGetFullAppPackageFilePath(string filename)
		{
			if (filename is null)
				throw new ArgumentNullException(nameof(filename));

			filename = NormalizePath(filename);
			return Path.Combine(AppContext.BaseDirectory, filename);
		}
	}

	public partial class FileBase
	{
		static readonly FrozenDictionary<string, string> ExtensionToMimeTypeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			{ ".jpg", "image/jpeg" },
			{ ".jpeg", "image/jpeg" },
			{ ".png", "image/png" },
			{ ".gif", "image/gif" },
			{ ".bmp", "image/bmp" },
			{ ".svg", "image/svg+xml" },
			{ ".webp", "image/webp" },
			{ ".tiff", "image/tiff" },
			{ ".tif", "image/tiff" },
			{ ".ico", "image/x-icon" },
			{ ".heic", "image/heic" },
			{ ".mp3", "audio/mpeg" },
			{ ".wav", "audio/wav" },
			{ ".flac", "audio/flac" },
			{ ".aac", "audio/aac" },
			{ ".ogg", "audio/ogg" },
			{ ".mp4", "video/mp4" },
			{ ".m4v", "video/x-m4v" },
			{ ".avi", "video/x-msvideo" },
			{ ".mov", "video/quicktime" },
			{ ".webm", "video/webm" },
			{ ".mkv", "video/x-matroska" },
			{ ".flv", "video/x-flv" },
			{ ".pdf", "application/pdf" },
			{ ".doc", "application/msword" },
			{ ".docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document" },
			{ ".xls", "application/vnd.ms-excel" },
			{ ".xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
			{ ".ppt", "application/vnd.ms-powerpoint" },
			{ ".pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation" },
			{ ".odt", "application/vnd.oasis.opendocument.text" },
			{ ".ods", "application/vnd.oasis.opendocument.spreadsheet" },
			{ ".odp", "application/vnd.oasis.opendocument.presentation" },
			{ ".txt", "text/plain" },
			{ ".csv", "text/csv" },
			{ ".rtf", "application/rtf" },
			{ ".html", "text/html" },
			{ ".htm", "text/html" },
			{ ".css", "text/css" },
			{ ".js", "application/javascript" },
			{ ".json", "application/json" },
			{ ".xml", "application/xml" },
			{ ".eml", "message/rfc822" },
			{ ".zip", "application/zip" },
			{ ".tar", "application/x-tar" },
			{ ".gz", "application/gzip" },
			{ ".7z", "application/x-7z-compressed" },
		}.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

		static string? PlatformGetContentType(string extension)
		{
			if (string.IsNullOrWhiteSpace(extension))
				return null;

			extension = extension.Trim();
			if (!extension.StartsWith('.', StringComparison.Ordinal))
				extension = "." + extension;

			return ExtensionToMimeTypeMap.TryGetValue(extension, out var mimeType) ? mimeType : null;
		}

		internal void Init(FileBase file)
		{
		}

		internal virtual Task<Stream> PlatformOpenReadAsync()
			=> Task.FromResult((Stream)File.OpenRead(FullPath));

		void PlatformInit(FileBase file)
		{
		}
	}
}
