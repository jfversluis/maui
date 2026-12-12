#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices;

namespace Microsoft.Maui.Storage
{
	partial class FilePickerImplementation : IFilePicker
	{
		Task<IEnumerable<FileResult>?> PlatformPickAsync(PickOptions? options, bool allowMultiple = false) =>
			PlatformUtils.InvokeOnMainThreadAsync(() => PickCoreAsync(options, allowMultiple));

		static async Task<IEnumerable<FileResult>?> PickCoreAsync(PickOptions? options, bool allowMultiple)
		{
			var dialog = Gtk.FileDialog.New();
			dialog.SetTitle(options?.PickerTitle ?? (allowMultiple ? "Select files" : "Select a file"));
			dialog.SetModal(true);

			var filter = CreateFilter(options?.FileTypes?.Value);
			if (filter is not null)
			{
				var filters = Gio.ListStore.New(Gtk.FileFilter.GetGType());
				filters.Append(filter);
				dialog.SetFilters(filters);
				dialog.SetDefaultFilter(filter);
			}

			var window = PlatformUtils.GetActiveWindow();

			if (!allowMultiple)
			{
				var file = await GtkFileDialogHelper.OpenAsync(dialog, window);
				var path = file?.GetPath();
				return path is null ? null : new[] { new FileResult(path) };
			}

			var files = await GtkFileDialogHelper.OpenMultipleAsync(dialog, window);
			if (files is null)
				return null;

			var results = new List<FileResult>();
			for (uint i = 0; i < files.GetNItems(); i++)
			{
				if (files.GetObject(i) is Gio.File selected && selected.GetPath() is string path)
					results.Add(new FileResult(path));
			}

			return results;
		}

		internal static Gtk.FileFilter? CreateFilter(IEnumerable<string>? fileTypes)
		{
			if (fileTypes is null)
				return null;

			Gtk.FileFilter? filter = null;
			foreach (var fileType in fileTypes)
			{
				var normalized = fileType?.Trim();
				if (string.IsNullOrEmpty(normalized))
					continue;

				filter ??= Gtk.FileFilter.New();

				if (normalized.Contains('/', StringComparison.Ordinal))
					filter.AddMimeType(normalized);
				else
					filter.AddSuffix(normalized.TrimStart('.'));
			}

			return filter;
		}
	}

	public partial class FilePickerFileType
	{
		static FilePickerFileType PlatformImageFileType() =>
			new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
			{
				{ DeviceInfoImplementation.GtkPlatform, new[] { "image/*" } }
			});

		static FilePickerFileType PlatformPngFileType() =>
			new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
			{
				{ DeviceInfoImplementation.GtkPlatform, new[] { FileExtensions.Png } }
			});

		static FilePickerFileType PlatformJpegFileType() =>
			new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
			{
				{ DeviceInfoImplementation.GtkPlatform, FileExtensions.AllJpeg }
			});

		static FilePickerFileType PlatformVideoFileType() =>
			new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
			{
				{ DeviceInfoImplementation.GtkPlatform, new[] { "video/*" } }
			});

		static FilePickerFileType PlatformPdfFileType() =>
			new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
			{
				{ DeviceInfoImplementation.GtkPlatform, new[] { FileExtensions.Pdf } }
			});
	}
}
