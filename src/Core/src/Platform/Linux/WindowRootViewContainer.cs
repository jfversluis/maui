using System.Collections.Generic;

namespace Microsoft.Maui.Platform;

/// <summary>
/// The child of every MAUI GTK window. Hosts the optional menu bar and toolbar, the window content
/// and modal pages stacked above it.
/// </summary>
internal partial class WindowRootViewContainer
{
	Gtk.Widget? _menuBar;
	Gtk.Widget? _toolbar;
	Gtk.Widget? _content;
	readonly Stack<Gtk.Widget> _modalStack = new();

	void Initialize()
	{
		SetOrientation(Gtk.Orientation.Vertical);
		SetHexpand(true);
		SetVexpand(true);
	}

	internal Gtk.Widget? Content => _content;

	internal int ModalCount => _modalStack.Count;

	internal Gtk.Widget? Toolbar => _toolbar;

	internal void SetMenuBar(Gtk.Widget? menuBar)
	{
		if (_menuBar == menuBar)
			return;

		if (_menuBar is not null && _menuBar.GetParent() == this)
			Remove(_menuBar);

		_menuBar = menuBar;

		if (menuBar is not null)
		{
			menuBar.Unparent();
			Prepend(menuBar);
		}
	}

	internal void SetToolbar(Gtk.Widget? toolbar)
	{
		if (_toolbar == toolbar)
			return;

		if (_toolbar is not null && _toolbar.GetParent() == this)
			Remove(_toolbar);

		_toolbar = toolbar;

		if (toolbar is null)
			return;

		toolbar.Unparent();
		toolbar.SetHexpand(true);
		toolbar.SetVexpand(false);
		InsertChildAfter(toolbar, _menuBar);
	}

	internal void SetContent(Gtk.Widget? content)
	{
		if (_content == content)
			return;

		if (_content is not null && _content.GetParent() == this)
			Remove(_content);

		_content = content;

		if (content is null)
			return;

		content.Unparent();
		content.SetHexpand(true);
		content.SetVexpand(true);
		content.SetVisible(_modalStack.Count == 0);
		InsertChildAfter(content, _toolbar ?? _menuBar);
	}

	internal void PushModal(Gtk.Widget page)
	{
		var currentTop = _modalStack.Count > 0 ? _modalStack.Peek() : _content;
		currentTop?.SetVisible(false);

		_modalStack.Push(page);
		page.Unparent();
		page.SetHexpand(true);
		page.SetVexpand(true);
		Append(page);
	}

	internal Gtk.Widget? PopModal()
	{
		if (_modalStack.Count == 0)
			return null;

		var modal = _modalStack.Pop();
		Remove(modal);

		var previousTop = _modalStack.Count > 0 ? _modalStack.Peek() : _content;
		previousTop?.SetVisible(true);

		return modal;
	}
}
