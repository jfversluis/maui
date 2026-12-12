using System.Runtime.CompilerServices;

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

	ContextFlyoutController(Gtk.Widget widget)
	{
		_widget = widget;
		_gesture = Gtk.GestureClick.New();
		_gesture.SetButton(SecondaryButton);
		_gesture.OnPressed += OnPressed;
		widget.AddController(_gesture);
	}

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
	}

	void OnPressed(Gtk.GestureClick sender, Gtk.GestureClick.PressedSignalArgs args)
	{
		if (_flyout is null || _context is null || _flyout.Count == 0)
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
		_gesture.OnPressed -= OnPressed;
		_widget.RemoveController(_gesture);
		_flyout = null;
		_context = null;
	}
}
