using System;

namespace Microsoft.Maui.Platform
{
	/// <summary>
	/// Raises <see cref="IButton.Pressed"/> and <see cref="IButton.Released"/> from the GTK button's active state,
	/// so visual states such as Pressed apply while the button is held by pointer or keyboard.
	/// GTK clears the active state before it emits <c>clicked</c>, so a click that follows a release raises only
	/// <see cref="IButton.Clicked"/>.
	/// </summary>
	sealed class ButtonPressTracker
	{
		readonly Func<IButton?> _getButton;
		bool _pressed;
		bool _clickMayFollowRelease;
		uint _clearReleaseId;

		public ButtonPressTracker(Func<IButton?> getButton) => _getButton = getButton;

		public void Connect(Gtk.Button platformView)
		{
			platformView.OnStateFlagsChanged += OnStateFlagsChanged;
			platformView.OnClicked += OnClicked;
		}

		public void Disconnect(Gtk.Button platformView)
		{
			platformView.OnStateFlagsChanged -= OnStateFlagsChanged;
			platformView.OnClicked -= OnClicked;
			_pressed = false;
			ClearPendingRelease();
		}

		void OnStateFlagsChanged(Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs args)
		{
			var active = (sender.GetStateFlags() & Gtk.StateFlags.Active) != 0;
			if (active == _pressed)
				return;

			_pressed = active;
			var button = _getButton();
			if (active)
			{
				ClearPendingRelease();
				button?.Pressed();
				return;
			}

			// A release outside the button emits no clicked, so forget the release once the loop is idle.
			_clickMayFollowRelease = true;
			if (_clearReleaseId == 0)
				_clearReleaseId = GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
				{
					_clearReleaseId = 0;
					_clickMayFollowRelease = false;
					return false;
				});
			button?.Released();
		}

		void ClearPendingRelease()
		{
			_clickMayFollowRelease = false;
			if (_clearReleaseId != 0)
			{
				GLib.Functions.SourceRemove(_clearReleaseId);
				_clearReleaseId = 0;
			}
		}

		void OnClicked(Gtk.Button sender, EventArgs args)
		{
			// Clicked can disconnect the handler (e.g. by popping the page), so capture the view first.
			if (_getButton() is not IButton button)
				return;

			if (_pressed || _clickMayFollowRelease)
			{
				ClearPendingRelease();
				button.Clicked();
				return;
			}

			// Programmatic activation without a visible press: raise the full sequence like other platforms.
			button.Pressed();
			button.Clicked();
			button.Released();
		}
	}
}
