using System;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform;

/// <summary>
/// Runs the MAUI measure and arrange pass for a layout panel that is not itself arranged by a
/// parent layout panel, such as the content of a window, a page in a navigation stack or the
/// content of a scroll viewer. GTK only reports committed allocations on the frame clock, so the
/// driver re-lays out on the tick after the allocation or the layout changes.
/// </summary>
internal sealed class RootLayoutDriver : IDisposable
{
	readonly LayoutPanel _panel;
	readonly Func<IView?> _getView;
	readonly Func<ILogger?> _getLogger;
	uint _tick;
	RootLayoutConstraints? _lastConstraints;
	bool _disposed;

	public RootLayoutDriver(LayoutPanel panel, Func<IView?> getView, Func<ILogger?> getLogger)
	{
		_panel = panel;
		_getView = getView;
		_getLogger = getLogger;
		_panel.OnNotify += OnNotify;
		_panel.OnMap += OnMap;
		Start();
	}

	void OnNotify(GObject.Object sender, GObject.Object.NotifySignalArgs args)
	{
		if (args.Pspec.GetName() == "parent")
		{
			_lastConstraints = null;
			Start();
		}
	}

	void OnMap(Gtk.Widget sender, EventArgs args)
	{
		_lastConstraints = null;
		Start();
	}

	void Start()
	{
		if (_disposed || _tick != 0)
			return;

		_tick = _panel.AddTickCallback((_, _) => Tick());
	}

	bool Tick()
	{
		var view = _getView();
		if (view is null || _panel.IsExternallyManaged || HasLayoutAncestor())
		{
			_tick = 0;
			_lastConstraints = null;
			return false;
		}

		var width = _panel.GetAllocatedWidth();
		var height = _panel.GetAllocatedHeight();
		ScrollOrientation? orientation = null;

		if (view.Parent is IScrollView scrollView && _panel.GetParent() is Gtk.Viewport viewport)
		{
			width = viewport.GetAllocatedWidth();
			height = viewport.GetAllocatedHeight();
			orientation = scrollView.Orientation;
		}

		var constraints = new RootLayoutConstraints(width, height, orientation);
		if (width <= 0 || height <= 0 || (_lastConstraints == constraints && !_panel.LayoutDirty))
			return true;

		// Record the attempt before running layout so a failing layout is retried on the next
		// allocation or invalidation rather than on every frame.
		_lastConstraints = constraints;

		try
		{
			view.InvalidateMeasure();
			_panel.LayoutDirty = false;

			var measure = constraints.MeasureConstraints;
			var measured = view.Measure(measure.Width, measure.Height);
			view.Arrange(constraints.ArrangeBounds(measured));
			_panel.RevealUnarrangedChildren();
		}
		catch (Exception ex)
		{
			_getLogger()?.LogError(ex, "GTK root layout failed at {Width}x{Height}", width, height);
		}

		return true;
	}

	bool HasLayoutAncestor()
	{
		for (var parent = _panel.GetParent(); parent is not null and not Gtk.Window; parent = parent.GetParent())
		{
			if (parent is LayoutPanel)
				return true;
		}

		return false;
	}

	public void Dispose()
	{
		if (_disposed)
			return;

		_disposed = true;
		_panel.OnNotify -= OnNotify;
		_panel.OnMap -= OnMap;

		if (_tick != 0)
			_panel.RemoveTickCallback(_tick);

		_tick = 0;
	}
}

internal readonly record struct RootLayoutConstraints(int Width, int Height, ScrollOrientation? Orientation)
{
	bool ScrollsHorizontally => Orientation is ScrollOrientation.Horizontal or ScrollOrientation.Both;

	bool ScrollsVertically => Orientation is ScrollOrientation.Vertical or ScrollOrientation.Both;

	public Size MeasureConstraints => new(
		ScrollsHorizontally ? double.PositiveInfinity : Width,
		ScrollsVertically ? double.PositiveInfinity : Height);

	public Rect ArrangeBounds(Size measured) => new(0, 0,
		ScrollsHorizontally ? Math.Max(Width, measured.Width) : Width,
		ScrollsVertically ? Math.Max(Height, measured.Height) : Height);
}
