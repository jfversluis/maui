using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Microsoft.Maui.Platform;

/// <summary>
/// Implemented by handlers that own a GTK menu model built from a tree of MAUI menu elements
/// (the menu bar and context flyouts). Nested menu handlers ask their root to rebuild when they change.
/// </summary>
internal interface IMenuModelRoot
{
	void InvalidateMenuModel();
}

/// <summary>
/// Builds <see cref="Gio.Menu"/> models from MAUI menu elements. GIO menu models are immutable
/// snapshots, so the whole model is rebuilt whenever an element changes.
/// </summary>
internal static class MenuModelBuilder
{
	internal const string ActionGroupName = "maui-menu";

	static readonly ConditionalWeakTable<IElementHandler, IMenuModelRoot> s_roots = new();
	static int s_actionId;

	internal static string CreateActionName() =>
		$"item{Interlocked.Increment(ref s_actionId)}";

	internal static void Populate(IMenuModelRoot root, Gio.Menu menu, IEnumerable<IMenuElement> elements, Gio.SimpleActionGroup actions, IMauiContext context, bool parentEnabled, List<(string Accelerator, Gio.SimpleAction Action)>? shortcuts = null)
	{
		menu.RemoveAll();

		var section = Gio.Menu.New();

		foreach (var element in elements)
		{
			var enabled = parentEnabled && element.IsEnabled;

			if (element is IMenuFlyoutSeparator)
			{
				if (section.GetNItems() > 0)
					menu.AppendSection(null, section);

				section = Gio.Menu.New();
				continue;
			}

			var handler = element.ToHandler(context);
			s_roots.AddOrUpdate(handler, root);

			if (element is IMenuFlyoutSubItem subItem && handler.PlatformView is Gio.Menu submenu)
			{
				Populate(root, submenu, subItem, actions, context, enabled, shortcuts);
				section.AppendSubmenu(subItem.Text ?? string.Empty, submenu);
			}
			else if (element is IMenuFlyoutItem flyoutItem && handler.PlatformView is Gio.SimpleAction action)
			{
				action.SetEnabled(enabled);
				actions.AddAction(action);

				var actionName = $"{ActionGroupName}.{action.GetName()}";
				var menuItem = Gio.MenuItem.New(element.Text ?? string.Empty, actionName);

				if (flyoutItem.KeyboardAccelerators is { Count: > 0 } accelerators)
				{
					var first = true;
					foreach (var accelerator in accelerators)
					{
						if (ToGtkAccelerator(accelerator) is not string gtkAccelerator)
							continue;

						// The popover shows the first accelerator next to the item, like other platforms' menus.
						if (first)
						{
							menuItem.SetAttributeValue("accel", GLib.Variant.NewString(gtkAccelerator));
							first = false;
						}

						shortcuts?.Add((gtkAccelerator, action));
					}
				}

				section.AppendItem(menuItem);
			}
		}

		if (section.GetNItems() > 0)
			menu.AppendSection(null, section);
	}

	/// <summary>
	/// Converts a MAUI keyboard accelerator into GTK accelerator syntax (for example <c>&lt;Control&gt;&lt;Shift&gt;f</c>).
	/// Returns <see langword="null"/> when the key is unknown or uses a modifier with no Linux equivalent (Cmd).
	/// </summary>
	internal static string? ToGtkAccelerator(IKeyboardAccelerator accelerator)
	{
		var key = accelerator.Key;
		if (string.IsNullOrEmpty(key) || accelerator.Modifiers.HasFlag(KeyboardAcceleratorModifiers.Cmd))
			return null;

		var keyName = key.Length == 1 ? key.ToLowerInvariant() : key;
		if (Gdk.Functions.KeyvalFromName(keyName) == 0xffffff)
			return null;

		var builder = new System.Text.StringBuilder();
		if (accelerator.Modifiers.HasFlag(KeyboardAcceleratorModifiers.Ctrl))
			builder.Append("<Control>");
		if (accelerator.Modifiers.HasFlag(KeyboardAcceleratorModifiers.Shift))
			builder.Append("<Shift>");
		if (accelerator.Modifiers.HasFlag(KeyboardAcceleratorModifiers.Alt))
			builder.Append("<Alt>");
		if (accelerator.Modifiers.HasFlag(KeyboardAcceleratorModifiers.Windows))
			builder.Append("<Super>");
		builder.Append(keyName);
		return builder.ToString();
	}

	/// <summary>
	/// Replaces the shortcuts of <paramref name="controller"/> with the collected menu accelerators.
	/// The shortcuts activate the GIO actions directly, so they work while the menu is closed or detached.
	/// </summary>
	internal static void UpdateShortcuts(Gtk.ShortcutController controller, List<(string Accelerator, Gio.SimpleAction Action)> shortcuts)
	{
		while (controller.GetObject(0) is Gtk.Shortcut existing)
			controller.RemoveShortcut(existing);

		foreach (var (accelerator, action) in shortcuts)
		{
			if (Gtk.ShortcutTrigger.ParseString(accelerator) is not { } trigger)
				continue;

			var target = action;
			controller.AddShortcut(Gtk.Shortcut.New(trigger, Gtk.CallbackAction.New((_, _) =>
			{
				if (!target.GetEnabled())
					return false;

				target.Activate(null);
				return true;
			})));
		}
	}

	internal static Gtk.ShortcutController CreateShortcutController()
	{
		var controller = Gtk.ShortcutController.New();
		controller.SetScope(Gtk.ShortcutScope.Global);
		return controller;
	}

	internal static void Track(IElementHandler handler, IMenuModelRoot root) =>
		s_roots.AddOrUpdate(handler, root);

	internal static void Invalidate(IElementHandler handler)
	{
		if (s_roots.TryGetValue(handler, out var root))
			root.InvalidateMenuModel();
	}
}
