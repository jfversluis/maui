#nullable disable
using System;
using Microsoft.Maui.Controls.Internals;

#pragma warning disable CS0612 // Type or member is obsolete
[assembly: Microsoft.Maui.Controls.Dependency(typeof(Microsoft.Maui.Controls.Compatibility.Platform.Linux.FontNamedSizeService))]
#pragma warning restore CS0612 // Type or member is obsolete

namespace Microsoft.Maui.Controls.Compatibility.Platform.Linux
{
	[Obsolete]
	class FontNamedSizeService : IFontNamedSizeService
	{
		// Sizes follow the GNOME/Adwaita type scale, relative to the 14px default GTK font.
		public double GetNamedSize(NamedSize size, Type targetElementType, bool useOldSizes) => size switch
		{
			NamedSize.Default => 14,
			NamedSize.Micro => 10,
			NamedSize.Small => 12,
			NamedSize.Medium => 14,
			NamedSize.Large => 18,
			NamedSize.Body => 14,
			NamedSize.Caption => 12,
			NamedSize.Header => 28,
			NamedSize.Subtitle => 18,
			NamedSize.Title => 21,
			_ => throw new ArgumentOutOfRangeException(nameof(size)),
		};
	}
}
