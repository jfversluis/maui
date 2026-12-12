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

	internal static void Populate(IMenuModelRoot root, Gio.Menu menu, IEnumerable<IMenuElement> elements, Gio.SimpleActionGroup actions, IMauiContext context, bool parentEnabled)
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
				Populate(root, submenu, subItem, actions, context, enabled);
				section.AppendSubmenu(subItem.Text ?? string.Empty, submenu);
			}
			else if (element is IMenuFlyoutItem && handler.PlatformView is Gio.SimpleAction action)
			{
				action.SetEnabled(enabled);
				actions.AddAction(action);
				section.Append(element.Text ?? string.Empty, $"{ActionGroupName}.{action.GetName()}");
			}
		}

		if (section.GetNItems() > 0)
			menu.AppendSection(null, section);
	}

	internal static void Track(IElementHandler handler, IMenuModelRoot root) =>
		s_roots.AddOrUpdate(handler, root);

	internal static void Invalidate(IElementHandler handler)
	{
		if (s_roots.TryGetValue(handler, out var root))
			root.InvalidateMenuModel();
	}
}
