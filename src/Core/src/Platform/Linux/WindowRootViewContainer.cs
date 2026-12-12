using System;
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
	readonly List<ModalLayer> _modalLayers = new();

	void Initialize()
	{
		SetOrientation(Gtk.Orientation.Vertical);
		SetHexpand(true);
		SetVexpand(true);
	}

	internal Gtk.Widget? Content => _content;

	internal int ModalCount => _modalLayers.Count;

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

	internal void SetToolbar(Gtk.Widget? toolbar) => SetToolbar(toolbar, null);

	/// <summary>
	/// Sets the toolbar of the layer that hosts <paramref name="owner"/>: the window itself, or the
	/// modal page it belongs to. An owner that is not attached yet belongs to the modal being pushed.
	/// </summary>
	internal void SetToolbar(Gtk.Widget? toolbar, Gtk.Widget? owner)
	{
		var layer = FindLayer(owner);
		if (layer is null)
		{
			SetMainToolbar(toolbar);
			return;
		}

		if (layer.Toolbar == toolbar)
			return;

		if (layer.Toolbar is not null && layer.Toolbar.GetParent() == layer.Host)
			layer.Host.Remove(layer.Toolbar);

		layer.Toolbar = toolbar;

		if (toolbar is null)
			return;

		toolbar.Unparent();
		toolbar.SetHexpand(true);
		toolbar.SetVexpand(false);
		layer.Host.Prepend(toolbar);
	}

	internal void RemoveToolbar(Gtk.Widget toolbar)
	{
		if (_toolbar == toolbar)
		{
			SetMainToolbar(null);
			return;
		}

		foreach (var layer in _modalLayers)
		{
			if (layer.Toolbar == toolbar)
			{
				if (toolbar.GetParent() == layer.Host)
					layer.Host.Remove(toolbar);

				layer.Toolbar = null;
				return;
			}
		}
	}

	ModalLayer? FindLayer(Gtk.Widget? owner)
	{
		if (owner is null || owner is Gtk.Window || _modalLayers.Count == 0)
			return null;

		for (var i = _modalLayers.Count - 1; i >= 0; i--)
		{
			if (owner == _modalLayers[i].Host || owner.IsAncestor(_modalLayers[i].Host))
				return _modalLayers[i];
		}

		if (owner == _content || (_content is not null && owner.IsAncestor(_content)))
			return null;

		return owner.GetRoot() is null ? _modalLayers[^1] : null;
	}

	void SetMainToolbar(Gtk.Widget? toolbar)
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
		toolbar.SetVisible(_modalLayers.Count == 0);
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
		content.SetVisible(_modalLayers.Count == 0);
		InsertChildAfter(content, _toolbar ?? _menuBar);
	}

	/// <summary>
	/// Pushes a modal layer that covers the window toolbar and content, then creates its page so
	/// toolbars mapped while the page is created land in the new layer.
	/// </summary>
	internal Gtk.Widget PushModal(Func<Gtk.Widget> createPage)
	{
		var host = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
		host.SetHexpand(true);
		host.SetVexpand(true);

		var layer = new ModalLayer(host);
		_modalLayers.Add(layer);

		Gtk.Widget page;
		try
		{
			page = createPage();
		}
		catch
		{
			_modalLayers.Remove(layer);
			throw;
		}

		SetLayerVisible(_modalLayers.Count - 2, false);

		page.Unparent();
		page.SetHexpand(true);
		page.SetVexpand(true);
		host.Append(page);
		layer.Page = page;
		Append(host);

		return page;
	}

	internal Gtk.Widget? PopModal()
	{
		if (_modalLayers.Count == 0)
			return null;

		var layer = _modalLayers[^1];
		_modalLayers.RemoveAt(_modalLayers.Count - 1);
		Remove(layer.Host);

		SetLayerVisible(_modalLayers.Count - 1, true);

		return layer.Page;
	}

	void SetLayerVisible(int index, bool visible)
	{
		if (index >= 0)
		{
			_modalLayers[index].Host.SetVisible(visible);
			return;
		}

		_toolbar?.SetVisible(visible);
		_content?.SetVisible(visible);
	}

	sealed class ModalLayer(Gtk.Box host)
	{
		public Gtk.Box Host { get; } = host;

		public Gtk.Widget? Toolbar { get; set; }

		public Gtk.Widget? Page { get; set; }
	}
}
