using System;

namespace Microsoft.Maui.Platform;

/// <summary>
/// A modal OK/Cancel window used by the Linux date and time pickers.
/// </summary>
internal sealed class PickerDialog
{
	readonly Gtk.Window _window;
	Action? _closed;

	PickerDialog(Gtk.Window window) => _window = window;

	internal static PickerDialog? Show(Gtk.Widget anchor, string title, Gtk.Widget content, Action onAccepted, Action onClosed)
	{
		if (anchor.GetRoot() is not Gtk.Window parent)
			return null;

		var window = Gtk.Window.New();
		window.SetTitle(title);
		window.SetModal(true);
		window.SetTransientFor(parent);
		window.SetResizable(false);
		window.SetDestroyWithParent(true);
		if (parent.GetApplication() is { } application)
			window.SetApplication(application);

		var dialog = new PickerDialog(window) { _closed = onClosed };

		var box = Gtk.Box.New(Gtk.Orientation.Vertical, 12);
		box.SetMarginTop(16);
		box.SetMarginBottom(16);
		box.SetMarginStart(16);
		box.SetMarginEnd(16);
		box.Append(content);

		var buttons = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
		buttons.SetHalign(Gtk.Align.End);
		var cancel = Gtk.Button.NewWithLabel("Cancel");
		cancel.OnClicked += (_, _) => window.Close();
		var ok = Gtk.Button.NewWithLabel("OK");
		ok.AddCssClass("suggested-action");
		ok.OnClicked += (_, _) =>
		{
			onAccepted();
			window.Close();
		};
		buttons.Append(cancel);
		buttons.Append(ok);
		box.Append(buttons);

		window.SetChild(box);
		window.SetDefaultWidget(ok);
		window.OnCloseRequest += (_, _) =>
		{
			dialog.RaiseClosed();
			return false;
		};
		window.Present();
		return dialog;
	}

	internal void Close() => _window.Close();

	void RaiseClosed()
	{
		var closed = _closed;
		_closed = null;
		closed?.Invoke();
	}
}
