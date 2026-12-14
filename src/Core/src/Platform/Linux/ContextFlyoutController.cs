using System.Runtime.CompilerServices;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Platform;

/// <summary>
/// Shows a view's <see cref="IContextFlyoutElement.ContextFlyout"/> as a GTK popover menu on secondary click.
/// </summary>
internal sealed class ContextFlyoutController
{
	const int SecondaryButton = 3;

	static readonly ConditionalWeakTable<Gtk.Widget, ContextFlyoutController> s_controllers = new();

	readonly Gtk.Widget _widget;
	readonly Gtk.GestureClick _gesture;
	IMenuFlyout? _flyout;
	IMauiContext? _context;
	Gtk.PopoverMenu? _popover;
	Gtk.ShortcutController? _shortcuts;

	ContextFlyoutController(Gtk.Widget widget)
	{
		_widget = widget;
		_gesture = Gtk.GestureClick.New();
		_gesture.SetButton(SecondaryButton);
		// Capture runs before the widget's own handlers, so the flyout replaces built-in context
		// menus such as GtkText's and WebKit's, like on other platforms.
		_gesture.SetPropagationPhase(Gtk.PropagationPhase.Capture);
		_gesture.OnPressed += OnPressed;
		widget.AddController(_gesture);
	}

	internal static ContextFlyoutController? Get(Gtk.Widget widget) =>
		s_controllers.TryGetValue(widget, out var controller) ? controller : null;

	internal static void Update(Gtk.Widget widget, IFlyout? flyout, IMauiContext context)
	{
		if (flyout is not IMenuFlyout menuFlyout)
		{
			if (s_controllers.TryGetValue(widget, out var existing))
			{
				existing.Detach();
				s_controllers.Remove(widget);
			}

			return;
		}

		if (!s_controllers.TryGetValue(widget, out var controller))
		{
			controller = new ContextFlyoutController(widget);
			s_controllers.Add(widget, controller);
		}

		controller.SetFlyout(menuFlyout, context);
	}

	void SetFlyout(IMenuFlyout flyout, IMauiContext context)
	{
		if (_flyout != flyout)
			DetachPopover();

		_flyout = flyout;
		_context = context;
		AttachShortcuts();
	}

	void AttachShortcuts()
	{
		if (_flyout is null || _context is null)
			return;

		if (_flyout.ToHandler(_context) is not MenuFlyoutHandler { Shortcuts: var shortcuts })
			return;

		if (_shortcuts == shortcuts)
			return;

		DetachShortcuts();

		// A controller belongs to one widget; when a flyout is shared, the first owner keeps its accelerators.
		if (shortcuts.GetWidget() is not null)
			return;

		_widget.AddController(shortcuts);
		_shortcuts = shortcuts;
	}

	void DetachShortcuts()
	{
		if (_shortcuts is null)
			return;

		if (_shortcuts.GetWidget() == _widget)
			_widget.RemoveController(_shortcuts);

		_shortcuts = null;
	}

	void OnPressed(Gtk.GestureClick sender, Gtk.GestureClick.PressedSignalArgs args)
	{
		if (_flyout is null || _context is null || _flyout.Count == 0 || HasNestedFlyout(_widget.Pick(args.X, args.Y, Gtk.PickFlags.Default)))
			return;

		if (_popover is null)
		{
			if (_flyout.ToHandler(_context).PlatformView is not Gtk.PopoverMenu popover)
				return;

			popover.Unparent();
			popover.SetParent(_widget);
			_popover = popover;
		}

		_popover.SetPointingTo(new Gdk.Rectangle { X = (int)args.X, Y = (int)args.Y, Width = 1, Height = 1 });
		_popover.Popup();
		sender.SetState(Gtk.EventSequenceState.Claimed);
	}

	// The innermost view with a context flyout shows its menu, so an outer flyout yields to a nested one.
	internal bool HasNestedFlyout(Gtk.Widget? target)
	{
		for (var widget = target; widget is not null && widget != _widget; widget = widget.GetParent())
		{
			if (s_controllers.TryGetValue(widget, out var nested) && nested._flyout is { Count: > 0 })
				return true;
		}

		return false;
	}

	void DetachPopover()
	{
		if (_popover is null)
			return;

		_popover.Popdown();
		if (_popover.GetParent() == _widget)
			_popover.Unparent();

		_popover = null;
	}

	void Detach()
	{
		DetachPopover();
		DetachShortcuts();
		_gesture.OnPressed -= OnPressed;
		_widget.RemoveController(_gesture);
		_flyout = null;
		_context = null;
	}
}
