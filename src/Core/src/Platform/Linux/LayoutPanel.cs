using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform;

/// <summary>
/// A custom GTK4 container that delegates layout to MAUI's cross-platform layout engine.
/// Extends Gtk.Fixed but replaces its FixedLayout with a CustomLayout so children are
/// always allocated at their MAUI-arranged sizes (not at GTK minimums, which would cause jitter).
/// IMPORTANT: Do NOT use Fixed.Put/Move/Remove on this widget — use AddChild/MoveChild/RemoveChild.
/// </summary>
public partial class LayoutPanel
{
	ICrossPlatformLayout? _crossPlatformLayout;
	readonly Dictionary<Gtk.Widget, Rect> _childBounds = new();
	readonly Dictionary<Gtk.Widget, Gsk.Transform?> _childTransforms = new();
	readonly Dictionary<Gtk.Widget, int> _unarrangedChildren = new();
	readonly Dictionary<Gtk.Widget, Rect> _viewFrames = new();
	uint _revealTickId;

	// Opacity MAUI wants for a child that is held transparent until it is arranged.
	static readonly ConditionalWeakTable<Gtk.Widget, StrongBox<double>> s_heldOpacity = new();

	// Frames an unarranged child stays transparent before it is drawn anyway, so a child whose
	// handler never reports bounds still appears with the allocation it had before this hold.
	const int MaxUnarrangedFrames = 3;

	/// <summary>
	/// Set to true when children or their measurements change so the root tick callback
	/// knows to re-measure and re-arrange even if the window size hasn't changed.
	/// </summary>
	public bool LayoutDirty { get; set; }

	internal static void InvalidateLayout(Gtk.Widget widget)
	{
		for (Gtk.Widget? current = widget; current != null; current = current.GetParent())
		{
			if (current is LayoutPanel panel)
				panel.LayoutDirty = true;
		}
		widget.QueueResize();
	}

	/// <summary>
	/// When true, this panel is driven by an external layout (e.g., CollectionView template)
	/// and should not run its own idle/tick layout passes.
	/// </summary>
	public bool IsExternallyManaged { get; set; }

	// Instance tracking: native widget pointer → managed panel.
	// Used by static P/Invoke callbacks to find the managed instance.
	static readonly System.Collections.Concurrent.ConcurrentDictionary<IntPtr, LayoutPanel> s_instances = new();

	// Native callback delegates — pinned as static fields to prevent GC.
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	delegate int RequestModeFuncNative(IntPtr widget);
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	delegate void MeasureFuncNative(IntPtr widget, int orientation, int forSize,
		out int minimum, out int natural, out int minimumBaseline, out int naturalBaseline);
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	delegate void AllocateFuncNative(IntPtr widget, int width, int height, int baseline);

	static readonly RequestModeFuncNative s_reqMode = NativeRequestMode;
	static readonly MeasureFuncNative s_measure = NativeMeasure;
	static readonly AllocateFuncNative s_allocate = NativeAllocate;

	/// <safety>Callbacks must match GTK's layout ABI and remain rooted for the layout's lifetime.</safety>
	[DllImport("libgtk-4.so.1")]
	static unsafe extern IntPtr gtk_custom_layout_new(IntPtr requestMode, IntPtr measure, IntPtr allocate);
	/// <safety>Pass a live widget and transfer ownership of a live layout manager.</safety>
	[DllImport("libgtk-4.so.1")]
	static unsafe extern void gtk_widget_set_layout_manager(IntPtr widget, IntPtr layoutManager);

	void Initialize()
	{
		SetHexpand(true);
		SetVexpand(true);

		var nativeHandle = Handle.DangerousGetHandle();
		s_instances[nativeHandle] = this;

		// Replace GTK's default FixedLayout with a custom one that allocates
		// children at MAUI-arranged sizes instead of GTK minimums.
		// SAFETY: The static delegates stay rooted for the process lifetime, this
		// widget is held in s_instances, and GTK takes ownership of the new layout.
		unsafe
		{
			var layoutPtr = gtk_custom_layout_new(
				Marshal.GetFunctionPointerForDelegate(s_reqMode),
				Marshal.GetFunctionPointerForDelegate(s_measure),
				Marshal.GetFunctionPointerForDelegate(s_allocate));
			gtk_widget_set_layout_manager(nativeHandle, layoutPtr);
		}
	}

	static int NativeRequestMode(IntPtr widget) => 2; // GTK_SIZE_REQUEST_CONSTANT_SIZE

	/// <summary>
	/// Reports 0 minimum height so the panel never pushes the window to grow.
	/// Natural size reflects the extent of all arranged children.
	/// </summary>
	static void NativeMeasure(IntPtr widget, int orientation, int forSize,
		out int minimum, out int natural, out int minimumBaseline, out int naturalBaseline)
	{
		minimum = 0;
		natural = 0;
		minimumBaseline = -1;
		naturalBaseline = -1;

		if (!s_instances.TryGetValue(widget, out var panel))
			return;

		foreach (var kvp in panel._childBounds)
		{
			var child = kvp.Key;
			if (!child.GetVisible())
				continue;
			var bounds = kvp.Value;

			if (orientation == 0) // GTK_ORIENTATION_HORIZONTAL
				natural = Math.Max(natural, (int)(bounds.X + bounds.Width));
			else
				natural = Math.Max(natural, (int)(bounds.Y + bounds.Height));
		}
	}

	/// <summary>
	/// Allocates each child at its MAUI-arranged size and position.
	/// Position is applied as a GskTransform translate, combined with any
	/// visual transforms (rotation, scale, etc.) stored via SetChildTransform.
	/// </summary>
	static void NativeAllocate(IntPtr widget, int width, int height, int baseline)
	{
		if (!s_instances.TryGetValue(widget, out var panel))
			return;

		for (var child = panel.GetFirstChild(); child != null; child = child.GetNextSibling())
		{
			if (!child.GetVisible())
				continue;

			// Popovers (e.g. context flyouts) size themselves; the parent only repositions them.
			if (child is Gtk.Popover popover)
			{
				popover.Present();
				continue;
			}

			if (panel._childBounds.TryGetValue(child, out var bounds))
			{
				Gsk.Transform? transform;
				if (panel._childTransforms.TryGetValue(child, out var customTransform) && customTransform != null)
				{
					transform = customTransform;
				}
				else if (bounds.X != 0 || bounds.Y != 0)
				{
					var pt = Graphene.Point.Alloc();
					pt.Init((float)bounds.X, (float)bounds.Y);
					transform = Gsk.Transform.New().Translate(pt);
				}
				else
				{
					transform = null;
				}

				// GTK requires allocations of at least a widget's minimum size; smaller ones give its
				// internal children negative sizes and fail measure assertions. Like GTK's own
				// containers, never allocate below the minimum (unarranged children are transparent).
				child.Measure(Gtk.Orientation.Horizontal, -1, out int minW, out _, out _, out _);
				var childWidth = Math.Max(minW, (int)bounds.Width);
				child.Measure(Gtk.Orientation.Vertical, childWidth, out int minH, out _, out _, out _);
				// A text view's minimum height is its whole content, but it scrolls its own content
				// (with GTK's default adjustments), so it can be allocated the arranged height.
				var childHeight = child is Gtk.TextView ? Math.Max(0, (int)bounds.Height) : Math.Max(minH, (int)bounds.Height);

				child.Allocate(childWidth, childHeight, -1, transform);
			}
			else
			{
				child.Measure(Gtk.Orientation.Horizontal, -1, out int minW, out _, out _, out _);
				child.Measure(Gtk.Orientation.Vertical, -1, out int minH, out _, out _, out _);
				child.Allocate(Math.Max(1, minW), Math.Max(1, minH), -1, null);
			}
		}
	}

	/// <summary>
	/// Adds a child widget to this panel.
	/// Uses SetParent directly (NOT Fixed.Put, which requires FixedLayout).
	/// The child is drawn transparent until MAUI arranges it. The root layout pass runs in a
	/// frame-clock tick and needs an allocated size, so a newly displayed page is painted
	/// once before it is arranged; without this, every child of that frame is drawn piled
	/// up at (0,0) at its minimum width. The child stays mapped, so focus, accessibility and
	/// measurement are unaffected.
	/// </summary>
	public void AddChild(Gtk.Widget child)
	{
		child.SetParent(this);
		_childBounds[child] = Rect.Zero;
		HoldUntilArranged(child);
		if (IsExternallyManaged)
			MarkExternallyManaged(child);
	}

	/// <summary>
	/// Applies a view's opacity, deferring it while the widget is held transparent until arranged.
	/// </summary>
	internal static void SetOpacity(Gtk.Widget widget, double opacity)
	{
		if (s_heldOpacity.TryGetValue(widget, out var held))
			held.Value = opacity;
		else
			widget.SetOpacity(opacity);
	}

	void HoldUntilArranged(Gtk.Widget child)
	{
		if (!s_heldOpacity.TryGetValue(child, out _))
		{
			s_heldOpacity.Add(child, new StrongBox<double>(child.GetOpacity()));
			child.SetOpacity(0);
		}

		_unarrangedChildren[child] = 0;
		if (_revealTickId == 0)
			_revealTickId = AddTickCallback((_, _) => RevealStaleChildren());
	}

	bool RevealStaleChildren()
	{
		foreach (var child in _unarrangedChildren.Keys.ToArray())
		{
			var frames = _unarrangedChildren[child] + 1;
			if (frames >= MaxUnarrangedFrames || child.GetParent() != this)
				RevealChild(child);
			else
				_unarrangedChildren[child] = frames;
		}

		if (_unarrangedChildren.Count > 0)
			return true;

		_revealTickId = 0;
		return false;
	}

	internal static void MarkExternallyManaged(Gtk.Widget widget)
	{
		if (widget is LayoutPanel panel)
			panel.IsExternallyManaged = true;

		for (var child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
			MarkExternallyManaged(child);
	}

	/// <summary>
	/// Updates a child's position within this panel.
	/// </summary>
	public void MoveChild(Gtk.Widget child, double x, double y)
	{
		if (_childBounds.TryGetValue(child, out var bounds))
			_childBounds[child] = new Rect(x, y, bounds.Width, bounds.Height);
		else
			_childBounds[child] = new Rect(x, y, 0, 0);
		RevealChild(child);
		QueueAllocate();
	}

	/// <summary>
	/// Stores the MAUI-arranged bounds for a child widget.
	/// The CustomLayout allocates children at these exact sizes.
	/// </summary>
	public void SetChildBounds(Gtk.Widget child, double x, double y, int width, int height)
	{
		_childBounds[child] = new Rect(x, y, width, height);
		RevealChild(child);
		// QueueResize (not QueueAllocate) so parent widgets like ScrolledWindow/Viewport
		// re-measure and discover the full content extent for scrolling.
		QueueResize();
	}

	/// <summary>
	/// Sets a custom visual transform (rotation, scale, translation) on a child.
	/// When set, this replaces the automatic position-based translate transform.
	/// The caller must include position translation in the transform.
	/// </summary>
	public new void SetChildTransform(Gtk.Widget child, Gsk.Transform? transform)
	{
		_childTransforms[child] = transform;
		QueueAllocate();
	}

	/// <summary>
	/// Removes a child widget from this panel.
	/// </summary>
	public void RemoveChild(Gtk.Widget child)
	{
		RevealChild(child);
		_childBounds.Remove(child);
		_childTransforms.Remove(child);
		_viewFrames.Remove(child);
		child.Unparent();
	}

	/// <summary>
	/// Positions a child at the frame MAUI arranged for <paramref name="view"/> and applies the
	/// view's translation, scale and rotation around its anchor.
	/// </summary>
	internal void ArrangeView(Gtk.Widget child, IView view, Rect frame)
	{
		_viewFrames[child] = frame;
		ApplyViewFrame(child, view, frame);
	}

	/// <summary>
	/// Re-applies the view's transform properties to the last frame arranged for the child.
	/// </summary>
	internal void UpdateChildTransform(Gtk.Widget child, IView view)
	{
		if (_viewFrames.TryGetValue(child, out var frame) && frame.Width > 0 && frame.Height > 0)
			ApplyViewFrame(child, view, frame);
	}

	void ApplyViewFrame(Gtk.Widget child, IView view, Rect frame)
	{
		double scaleX = view.Scale * view.ScaleX;
		double scaleY = view.Scale * view.ScaleY;
		bool hasScale = scaleX != 1.0 || scaleY != 1.0;
		bool hasRotation = view.Rotation != 0;
		int width = (int)frame.Width;
		int height = (int)frame.Height;

		if (!hasScale && !hasRotation)
		{
			SetChildTransform(child, null);
			SetChildBounds(child, frame.X + view.TranslationX, frame.Y + view.TranslationY, width, height);
			return;
		}

		// The custom transform replaces the position translate, so the child is allocated at
		// the origin and the transform moves it to its frame and applies the anchor transform.
		float anchorX = (float)(view.AnchorX * frame.Width);
		float anchorY = (float)(view.AnchorY * frame.Height);
		var transform = Gsk.Transform.New()
			.Translate(CreatePoint((float)(frame.X + view.TranslationX) + anchorX, (float)(frame.Y + view.TranslationY) + anchorY));
		if (hasRotation)
			transform = transform?.Rotate((float)view.Rotation);
		if (hasScale)
			transform = transform?.Scale((float)scaleX, (float)scaleY);
		transform = transform?.Translate(CreatePoint(-anchorX, -anchorY));

		SetChildBounds(child, 0, 0, width, height);
		SetChildTransform(child, transform);
	}

	static Graphene.Point CreatePoint(float x, float y)
	{
		var point = Graphene.Point.Alloc();
		point.Init(x, y);
		return point;
	}

	public ICrossPlatformLayout? CrossPlatformLayout
	{
		get => _crossPlatformLayout;
		set
		{
			_crossPlatformLayout = value;
			QueueResize();
		}
	}

	public Size CrossPlatformMeasure(double widthConstraint, double heightConstraint)
	{
		if (_crossPlatformLayout == null)
			return Size.Zero;

		return _crossPlatformLayout.CrossPlatformMeasure(widthConstraint, heightConstraint);
	}

	public Size CrossPlatformArrange(Rect bounds)
	{
		if (_crossPlatformLayout == null)
			return bounds.Size;

		var size = _crossPlatformLayout.CrossPlatformArrange(bounds);
		RevealUnarrangedChildren();
		return size;
	}

	/// <summary>
	/// Arranges a child at the specified bounds. Used by externally-managed panels
	/// (e.g., CollectionView templates) that bypass the normal MAUI layout cycle.
	/// </summary>
	public void ArrangeChild(Gtk.Widget child, Rect bounds)
	{
		_childBounds[child] = bounds;
		RevealChild(child);
		QueueAllocate();
	}

	/// <summary>
	/// Draws any child that this panel's layout pass did not arrange (for example a view whose
	/// handler does not report bounds), so it is drawn with the allocation it had before this hold.
	/// </summary>
	internal void RevealUnarrangedChildren()
	{
		foreach (var child in _unarrangedChildren.Keys.ToArray())
			RevealChild(child);
	}

	void RevealChild(Gtk.Widget child)
	{
		if (!_unarrangedChildren.Remove(child))
			return;

		if (s_heldOpacity.TryGetValue(child, out var held))
		{
			s_heldOpacity.Remove(child);
			child.SetOpacity(held.Value);
		}
	}

	/// <summary>
	/// Clean up all children and instance tracking when disposing.
	/// </summary>
	public override void Dispose()
	{
		s_instances.TryRemove(Handle.DangerousGetHandle(), out _);
		RevealUnarrangedChildren();
		while (GetFirstChild() is Gtk.Widget child)
		{
			_childBounds.Remove(child);
			_childTransforms.Remove(child);
			_viewFrames.Remove(child);
			child.Unparent();
		}
		base.Dispose();
	}
}
