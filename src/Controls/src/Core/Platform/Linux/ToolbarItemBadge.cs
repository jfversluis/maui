using System.Runtime.CompilerServices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.Platform
{
	/// <summary>
	/// Shows <see cref="ToolbarItem.BadgeText"/> as a pill (or a dot for an empty string) over the top-end corner of a toolbar button.
	/// </summary>
	static class ToolbarItemBadge
	{
		static readonly ConditionalWeakTable<Gtk.Button, Gtk.Label> s_badges = new();

		/// <summary>Shows, updates or hides the item's badge on its toolbar button.</summary>
		/// <remarks>The button content only moves into an overlay once a badge is first shown, so unbadged buttons keep their plain label.</remarks>
		internal static void Update(Gtk.Button button, ToolbarItem item)
		{
			var text = item.BadgeText;
			if (!s_badges.TryGetValue(button, out var badge))
			{
				if (text is null)
					return;
				badge = AttachBadge(button);
			}

			badge.SetVisible(text is not null);
			// Room above and after the content lets the badge sit on the corner instead of covering a small icon.
			if (badge.GetParent() is Gtk.Overlay overlay && overlay.GetChild() is { } content)
			{
				content.SetMarginTop(text is null ? 0 : 7);
				content.SetMarginEnd(text is null ? 0 : 10);
			}
			button.SetAccessibleText(Gtk.AccessibleProperty.Description, text);
			if (text is null)
				return;

			badge.SetText(text);

			var background = (item.BadgeColor ?? DefaultBadgeColor).ToCssColor();
			var foreground = (item.BadgeTextColor ?? Colors.White).ToCssColor();
			var size = text.Length == 0
				? "min-width: 8px; min-height: 8px; padding: 0;"
				: "min-width: 16px; min-height: 16px; padding: 0 4px;";
			badge.UpdateCss($"background: {background}; color: {foreground}; border-radius: 999px; font-size: 9px; font-weight: bold; {size}", "ToolbarItemBadge");
		}

		static Gtk.Label AttachBadge(Gtk.Button button)
		{
			var content = button.GetChild();
			var overlay = Gtk.Overlay.New();
			if (content is not null)
			{
				button.SetChild(null);
				overlay.SetChild(content);
			}

			var badge = Gtk.Label.New(null);
			badge.SetHalign(Gtk.Align.End);
			badge.SetValign(Gtk.Align.Start);
			badge.SetCanTarget(false);
			badge.SetCanFocus(false);
			badge.AddCssClass("maui-toolbar-badge");
			overlay.AddOverlay(badge);
			button.SetChild(overlay);
			s_badges.AddOrUpdate(button, badge);
			return badge;
		}

		// The GNOME palette's destructive red, matching the red badges of the other platforms.
		static readonly Color DefaultBadgeColor = Color.FromArgb("#E01B24");
	}
}
