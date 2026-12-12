using System;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform;

/// <summary>
/// Hosts a single cross-platform view inside a native GTK container (a box, paned or stack).
/// The owning handler measures and arranges the view through this panel, because native
/// containers do not run the MAUI layout pass for their children.
/// </summary>
internal sealed class HostedContentPanel : ICrossPlatformLayout
{
	IView? _view;

	public HostedContentPanel()
	{
		Panel = LayoutPanel.NewWithProperties([]);
		Panel.CrossPlatformLayout = this;
	}

	public LayoutPanel Panel { get; }

	public IView? View => _view;

	public void SetView(IView? view, IMauiContext mauiContext)
	{
		_view = view;

		Gtk.Widget? content = view is null ? null : (Gtk.Widget)view.ToPlatform(mauiContext);

		for (var child = Panel.GetFirstChild(); child is not null;)
		{
			var next = child.GetNextSibling();
			if (child != content)
				Panel.RemoveChild(child);
			child = next;
		}

		if (content is not null && content.GetParent() != Panel)
		{
			if (content.GetParent() is LayoutPanel previousPanel)
				previousPanel.RemoveChild(content);
			else
				content.Unparent();

			Panel.AddChild(content);
		}

		LayoutPanel.InvalidateLayout(Panel);
	}

	public void Clear()
	{
		_view = null;

		while (Panel.GetFirstChild() is Gtk.Widget child)
			Panel.RemoveChild(child);
	}

	public Size Measure(double widthConstraint, double heightConstraint) =>
		_view?.Measure(widthConstraint, heightConstraint) ?? Size.Zero;

	/// <summary>
	/// Sizes the panel to <paramref name="size"/> and arranges the hosted view to fill it.
	/// </summary>
	public void Arrange(Size size)
	{
		var width = Math.Max(0, size.Width);
		var height = Math.Max(0, size.Height);

		Panel.SetSizeRequest((int)Math.Ceiling(width), (int)Math.Ceiling(height));

		if (_view is not null)
		{
			_view.Measure(width, height);
			Panel.CrossPlatformArrange(new Rect(0, 0, width, height));
		}
	}

	Size ICrossPlatformLayout.CrossPlatformMeasure(double widthConstraint, double heightConstraint) =>
		Measure(widthConstraint, heightConstraint);

	Size ICrossPlatformLayout.CrossPlatformArrange(Rect bounds)
	{
		_view?.Arrange(bounds);
		return bounds.Size;
	}
}
