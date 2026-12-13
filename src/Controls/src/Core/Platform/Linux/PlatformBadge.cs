using System.Runtime.CompilerServices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.Platform
{
	/// <summary>
	/// Shows badge text as a pill (or a dot for an empty string) on toolbar buttons and tab headers.
	/// </summary>
	static class PlatformBadge
	{
		const string CssClass = "maui-badge";

		static readonly ConditionalWeakTable<Gtk.Button, Gtk.Label> s_toolbarBadges = new();

		// The GNOME palette's destructive red, matching the red badges of the other platforms.
		static readonly Color DefaultBadgeColor = Color.FromArgb("#E01B24");

		/// <summary>Shows, updates or hides the item's badge on its toolbar button.</summary>
		/// <remarks>The button content only moves into an overlay once a badge is first shown, so unbadged buttons keep their plain label.</remarks>
		internal static void UpdateToolbarItem(Gtk.Button button, ToolbarItem item)
		{
			var text = item.BadgeText;
			if (!s_toolbarBadges.TryGetValue(button, out var badge))
			{
				if (text is null)
					return;
				badge = AttachToButton(button);
			}

			Update(badge, text, item.BadgeColor, item.BadgeTextColor);
			button.SetAccessibleText(Gtk.AccessibleProperty.Description, text);
			// Room above and after the content lets the badge sit on the corner instead of covering a small icon.
			if (badge.GetParent() is Gtk.Overlay overlay && overlay.GetChild() is { } content)
			{
				content.SetMarginTop(text is null ? 0 : 7);
				content.SetMarginEnd(text is null ? 0 : 10);
			}
		}

		/// <summary>Creates a tab header that shows <paramref name="title"/> followed by its badge.</summary>
		internal static Gtk.Box CreateTabHeader(Gtk.Label title, out Gtk.Label badge)
		{
			var header = Gtk.Box.New(Gtk.Orientation.Horizontal, 6);
			header.Append(title);
			badge = Create();
			badge.SetValign(Gtk.Align.Center);
			badge.SetVisible(false);
			header.Append(badge);
			return header;
		}

		/// <summary>Shows <paramref name="text"/> in the badge, a dot for an empty string, or hides it for <see langword="null"/>.</summary>
		internal static void Update(Gtk.Label badge, string? text, Color? background, Color? foreground)
		{
			badge.SetVisible(text is not null);
			if (text is null)
				return;

			badge.SetText(text);
			// An empty label still reserves a text line, so the dot shrinks its font to stay round.
			var size = text.Length == 0
				? "min-width: 8px; min-height: 8px; padding: 0; font-size: 1px;"
				: "min-width: 16px; min-height: 16px; padding: 0 4px; font-size: 9px;";
			badge.UpdateCss($"background: {(background ?? DefaultBadgeColor).ToCssColor()}; color: {(foreground ?? Colors.White).ToCssColor()}; border-radius: 999px; font-weight: bold; {size}", "Badge");
		}

		static Gtk.Label Create()
		{
			var badge = Gtk.Label.New(null);
			badge.SetCanTarget(false);
			badge.SetCanFocus(false);
			badge.AddCssClass(CssClass);
			return badge;
		}

		static Gtk.Label AttachToButton(Gtk.Button button)
		{
			var content = button.GetChild();
			var overlay = Gtk.Overlay.New();
			if (content is not null)
			{
				button.SetChild(null);
				overlay.SetChild(content);
			}

			var badge = Create();
			badge.SetHalign(Gtk.Align.End);
			badge.SetValign(Gtk.Align.Start);
			overlay.AddOverlay(badge);
			button.SetChild(overlay);
			s_toolbarBadges.AddOrUpdate(button, badge);
			return badge;
		}
	}
}
