#nullable enable
using System;
using System.IO;

namespace Microsoft.Maui
{
	/// <inheritdoc/>
	public partial class FontRegistrar : IFontRegistrar
	{
		static readonly string[] s_fontExtensions = [".ttf", ".otf", ".ttc"];

		static string? LoadNativeAppFont(string font, string filename, string? alias)
		{
			var baseDirectory = AppContext.BaseDirectory;
			var hasExtension = Path.HasExtension(filename);

			foreach (var folder in new[] { "", "Fonts", Path.Combine("Resources", "Fonts") })
			{
				var candidate = Path.Combine(baseDirectory, folder, filename);
				if (File.Exists(candidate))
					return candidate;

				if (hasExtension)
					continue;

				foreach (var extension in s_fontExtensions)
				{
					if (File.Exists(candidate + extension))
						return candidate + extension;
				}
			}

			throw new FileNotFoundException($"Native font with the name {filename} was not found.");
		}
	}
}
