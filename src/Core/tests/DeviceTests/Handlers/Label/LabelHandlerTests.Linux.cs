using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests
{
	public partial class LabelHandlerTests
	{
		Gtk.Label GetPlatformLabel(LabelHandler labelHandler) =>
			labelHandler.PlatformView;

		string GetNativeText(LabelHandler labelHandler) =>
			GetPlatformLabel(labelHandler).GetText();

		Color GetNativeTextColor(LabelHandler labelHandler) =>
			GetPlatformLabel(labelHandler).GetNativeForegroundColor();

		double GetNativeCharacterSpacing(LabelHandler labelHandler) =>
			GetPlatformLabel(labelHandler).GetNativeLetterSpacing();

		double GetNativeLineHeight(LabelHandler labelHandler) =>
			GetPlatformLabel(labelHandler).GetNativeLineHeight();

		float GetNativeHorizontalTextAlignment(LabelHandler labelHandler) =>
			GetPlatformLabel(labelHandler).GetXalign();

		bool GetNativeIsTextSelectable(LabelHandler labelHandler) =>
			GetPlatformLabel(labelHandler).GetSelectable();
	}
}
