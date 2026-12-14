#nullable enable
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Microsoft.Maui
{
	/// <inheritdoc/>
	public class FontManager : IFontManager
	{
		readonly ConcurrentDictionary<string, string> _fontFamilyCache = new(StringComparer.Ordinal);
		readonly ConcurrentDictionary<string, byte> _registeredFontFiles = new(StringComparer.Ordinal);
		readonly IFontRegistrar _fontRegistrar;
		readonly IServiceProvider? _serviceProvider;

		/// <inheritdoc/>
		public double DefaultFontSize => 14;

		/// <summary>
		/// Creates a new <see cref="FontManager"/> instance.
		/// </summary>
		/// <param name="fontRegistrar">A <see cref="IFontRegistrar"/> instance to retrieve details from about registered fonts.</param>
		/// <param name="serviceProvider">The applications <see cref="IServiceProvider"/>.
		/// Typically this is provided through dependency injection.</param>
		public FontManager(IFontRegistrar fontRegistrar, IServiceProvider? serviceProvider = null)
		{
			_fontRegistrar = fontRegistrar;
			_serviceProvider = serviceProvider;
		}

		/// <summary>
		/// Builds the GTK CSS declarations (font-size, font-family, weight and slant) for a font.
		/// Registered app fonts are added to fontconfig the first time they are used.
		/// </summary>
		internal string GetFontCss(Font font)
		{
			if (font == Font.Default)
				return string.Empty;

			var css = new StringBuilder();
			AppendSize(css, font);

			var family = ResolveFontFamily(font.Family);
			if (!string.IsNullOrWhiteSpace(family))
				css.Append("font-family: \"").Append(EscapeCss(family)).Append("\"; ");

			AppendWeightAndSlant(css, font);
			return css.ToString();
		}

		internal static string GetFallbackFontCss(Font font)
		{
			if (font == Font.Default)
				return string.Empty;

			var css = new StringBuilder();
			AppendSize(css, font);

			if (!string.IsNullOrWhiteSpace(font.Family))
				css.Append("font-family: \"").Append(EscapeCss(font.Family)).Append("\"; ");

			AppendWeightAndSlant(css, font);
			return css.ToString();
		}

		internal string? ResolveFontFamily(string? fontFamily)
		{
			if (string.IsNullOrWhiteSpace(fontFamily))
				return null;

			return _fontFamilyCache.GetOrAdd(fontFamily, ResolveFontFamilyCore);
		}

		string ResolveFontFamilyCore(string fontFamily)
		{
			var fontPath = _fontRegistrar.GetFont(fontFamily);
			if (string.IsNullOrWhiteSpace(fontPath) && TryGetFontFileName(fontFamily, out var fileName))
				fontPath = _fontRegistrar.GetFont(fileName);

			if (string.IsNullOrWhiteSpace(fontPath) || !File.Exists(fontPath))
				return fontFamily;

			if (EnsureFontRegistered(fontPath))
				FontConfigNative.NotifyFontMapChanged();

			try
			{
				return TryReadFontFamilyName(fontPath) ?? Path.GetFileNameWithoutExtension(fontPath);
			}
			catch (Exception ex) when (ex is IOException or InvalidDataException or DecoderFallbackException)
			{
				_serviceProvider?.CreateLogger<FontManager>()?.LogWarning(ex, "Unable to read font metadata for '{FontPath}'.", fontPath);
			}

			return Path.GetFileNameWithoutExtension(fontPath);
		}

		// Accepts the "path/file.ttf#Family" form that Android and Windows resolve, mapping it to the registered file name.
		static bool TryGetFontFileName(string fontFamily, out string fileName)
		{
			var hashIndex = fontFamily.IndexOf('#', StringComparison.Ordinal);
			var file = hashIndex >= 0 ? fontFamily.Substring(0, hashIndex) : fontFamily;
			fileName = Path.GetFileName(file);

			return !string.IsNullOrWhiteSpace(fileName)
				&& !string.Equals(fileName, fontFamily, StringComparison.Ordinal)
				&& Path.HasExtension(fileName);
		}

		bool EnsureFontRegistered(string fontPath)
		{
			if (!_registeredFontFiles.TryAdd(fontPath, 0))
				return false;

			if (FontConfigNative.TryAddAppFont(fontPath))
				return true;

			_registeredFontFiles.TryRemove(fontPath, out _);
			_serviceProvider?.CreateLogger<FontManager>()?.LogWarning("Unable to register app font '{FontPath}' with fontconfig.", fontPath);
			return false;
		}

		static string? TryReadFontFamilyName(string fontPath)
		{
			using var stream = File.OpenRead(fontPath);
			using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

			if (stream.Length < 12)
				return null;

			stream.Position = 4;
			var tableCount = ReadUInt16BigEndian(reader);
			stream.Position += 6;

			uint nameTableOffset = 0;
			uint nameTableLength = 0;

			for (var i = 0; i < tableCount; i++)
			{
				var tag = reader.ReadBytes(4);
				stream.Position += 4;
				var offset = ReadUInt32BigEndian(reader);
				var length = ReadUInt32BigEndian(reader);

				if (tag.Length == 4 && tag[0] == (byte)'n' && tag[1] == (byte)'a' && tag[2] == (byte)'m' && tag[3] == (byte)'e')
				{
					nameTableOffset = offset;
					nameTableLength = length;
					break;
				}
			}

			if (nameTableOffset == 0 || nameTableLength == 0 || nameTableOffset + nameTableLength > stream.Length)
				return null;

			stream.Position = nameTableOffset;
			_ = ReadUInt16BigEndian(reader);
			var nameRecordCount = ReadUInt16BigEndian(reader);
			var stringStorageOffset = ReadUInt16BigEndian(reader);
			var recordsOffset = stream.Position;

			string? firstFamily = null;
			for (var i = 0; i < nameRecordCount; i++)
			{
				stream.Position = recordsOffset + (i * 12);
				var platformId = ReadUInt16BigEndian(reader);
				var encodingId = ReadUInt16BigEndian(reader);
				var languageId = ReadUInt16BigEndian(reader);
				var nameId = ReadUInt16BigEndian(reader);
				var length = ReadUInt16BigEndian(reader);
				var offset = ReadUInt16BigEndian(reader);

				// Name ID 1 is the font family name.
				if (nameId != 1)
					continue;

				var absoluteStringOffset = nameTableOffset + stringStorageOffset + offset;
				if (absoluteStringOffset + length > stream.Length)
					continue;

				stream.Position = absoluteStringOffset;
				var family = DecodeNameRecord(platformId, encodingId, reader.ReadBytes(length))?.Trim();
				if (string.IsNullOrEmpty(family))
					continue;

				if (languageId == 0x0409)
					return family;

				firstFamily ??= family;
			}

			return firstFamily;
		}

		static string? DecodeNameRecord(ushort platformId, ushort encodingId, byte[] data)
		{
			if (data.Length == 0)
				return null;

			if (platformId == 0 || platformId == 3)
				return Encoding.BigEndianUnicode.GetString(data);

			if (platformId == 1 && encodingId == 0)
				return Encoding.ASCII.GetString(data);

			return null;
		}

		static void AppendSize(StringBuilder css, Font font)
		{
			if (font.Size > 0 && !double.IsNaN(font.Size))
				css.Append(FormattableString.Invariant($"font-size: {font.Size}px; "));
		}

		static void AppendWeightAndSlant(StringBuilder css, Font font)
		{
			if (font.Weight != FontWeight.Regular)
				css.Append("font-weight: ").Append((int)font.Weight).Append("; ");

			if (font.Slant == FontSlant.Italic)
				css.Append("font-style: italic; ");
		}

		static string EscapeCss(string value) =>
			value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

		static ushort ReadUInt16BigEndian(BinaryReader reader)
		{
			var b1 = reader.ReadByte();
			var b2 = reader.ReadByte();
			return (ushort)((b1 << 8) | b2);
		}

		static uint ReadUInt32BigEndian(BinaryReader reader)
		{
			var b1 = (uint)reader.ReadByte();
			var b2 = (uint)reader.ReadByte();
			var b3 = (uint)reader.ReadByte();
			var b4 = (uint)reader.ReadByte();
			return (b1 << 24) | (b2 << 16) | (b3 << 8) | b4;
		}

		static class FontConfigNative
		{
			[DllImport("libfontconfig.so.1", EntryPoint = "FcConfigGetCurrent")]
			static safe extern IntPtr FcConfigGetCurrent();

			/// <safety>Pass the live current fontconfig configuration and a valid font filename.</safety>
			[DllImport("libfontconfig.so.1", EntryPoint = "FcConfigAppFontAddFile", CharSet = CharSet.Ansi)]
			[return: MarshalAs(UnmanagedType.I1)]
			static unsafe extern bool FcConfigAppFontAddFile(IntPtr config, string fileName);

			[DllImport("libpangocairo-1.0.so.0", EntryPoint = "pango_cairo_font_map_get_default")]
			static safe extern IntPtr PangoCairoFontMapGetDefault();

			/// <safety>Pass the live default Pango fontconfig font map.</safety>
			[DllImport("libpangoft2-1.0.so.0", EntryPoint = "pango_fc_font_map_config_changed")]
			static unsafe extern void PangoFcFontMapConfigChanged(IntPtr fontMap);

			public static bool TryAddAppFont(string fontFilePath)
			{
				var config = FcConfigGetCurrent();
				if (config == IntPtr.Zero)
					return false;

				// SAFETY: fontconfig owns this current configuration throughout the call.
				return unsafe (FcConfigAppFontAddFile(config, fontFilePath));
			}

			public static void NotifyFontMapChanged()
			{
				var fontMap = PangoCairoFontMapGetDefault();
				if (fontMap != IntPtr.Zero)
				{
					// SAFETY: Pango owns its default font map throughout this notification.
					unsafe
					{
						PangoFcFontMapConfigChanged(fontMap);
					}
				}
			}
		}
	}
}
