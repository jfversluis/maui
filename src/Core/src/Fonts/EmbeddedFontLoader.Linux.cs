#nullable enable
using System;
using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;

namespace Microsoft.Maui
{
	/// <inheritdoc/>
	public partial class EmbeddedFontLoader
	{
		const string FontCacheFolderName = "Fonts";

		/// <inheritdoc/>
		public string? LoadFont(EmbeddedFont font)
		{
			if (string.IsNullOrWhiteSpace(font.FontName))
				throw new InvalidOperationException("FontName for embedded font was null or empty.");
			if (font.ResourceStream is null)
				throw new InvalidOperationException("ResourceStream for embedded font was null.");

			var directory = Path.Combine(FileSystem.CacheDirectory, FontCacheFolderName);
			var file = Path.Combine(directory, Path.GetFileName(font.FontName));
			if (File.Exists(file))
				return file;

			try
			{
				Directory.CreateDirectory(directory);
				using (var fileStream = File.Create(file))
				{
					font.ResourceStream.CopyTo(fileStream);
				}

				return file;
			}
			catch (Exception ex)
			{
				_serviceProvider?.CreateLogger<FontManager>()?.LogWarning(ex, "Unable to copy font {Font} to the local file system.", font.FontName);
			}

			try
			{
				if (File.Exists(file))
					File.Delete(file);
			}
			catch (Exception ex)
			{
				_serviceProvider?.CreateLogger<FontManager>()?.LogWarning(ex, "Unable to delete font {Font} from local file system.", font.FontName);
			}

			return null;
		}
	}
}
