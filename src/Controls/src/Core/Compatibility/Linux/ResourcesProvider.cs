#nullable disable
using System;
using Microsoft.Maui.Controls.Internals;

namespace Microsoft.Maui.Controls.Compatibility.Platform.Linux
{
	/// <summary>Provides the <see cref="Device.Styles"/> label styles from the GNOME/Adwaita type scale.</summary>
	[Obsolete]
	sealed class ResourcesProvider : ISystemResourcesProvider, IDeviceStylesResourcesProvider
	{
		public IResourceDictionary GetSystemResources() => new ResourceDictionary
		{
			[Device.Styles.TitleStyleKey] = CreateStyle(NamedSize.Title, FontAttributes.Bold),
			[Device.Styles.SubtitleStyleKey] = CreateStyle(NamedSize.Subtitle, FontAttributes.None),
			[Device.Styles.BodyStyleKey] = CreateStyle(NamedSize.Body, FontAttributes.None),
			[Device.Styles.CaptionStyleKey] = CreateStyle(NamedSize.Caption, FontAttributes.None),
			[Device.Styles.ListItemTextStyleKey] = CreateStyle(NamedSize.Body, FontAttributes.None),
			[Device.Styles.ListItemDetailTextStyleKey] = CreateStyle(NamedSize.Caption, FontAttributes.None),
		};

		static Style CreateStyle(NamedSize size, FontAttributes attributes)
		{
			var style = new Style(typeof(Label));
			style.Setters.Add(Label.FontSizeProperty, new FontNamedSizeService().GetNamedSize(size, typeof(Label), false));
			style.Setters.Add(Label.FontAttributesProperty, attributes);
			return style;
		}
	}
}
