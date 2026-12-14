using System;
using System.Collections.Generic;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	/// <summary>
	/// The Linux swipe view keeps the swipe items in boxes behind the content and moves the content
	/// with a drag gesture (touch or primary mouse button). Opening and closing are not animated.
	/// </summary>
	public partial class SwipeViewHandler : ViewHandler<ISwipeView, Gtk.Box>
	{
		const double DragStartDistance = 8;
		const double MinimumItemWidth = 80;
		const double MinimumItemHeight = 56;

		static readonly SwipeDirection[] Directions = [SwipeDirection.Right, SwipeDirection.Left, SwipeDirection.Down, SwipeDirection.Up];

		readonly Dictionary<SwipeDirection, SwipeSide> _sides = new();
		LayoutPanel? _surface;
		HostedContentPanel? _content;
		Gtk.GestureDrag? _drag;
		Gtk.GestureClick? _contentClick;
		Size _size;
		double _offset;
		double _dragStartOffset;
		SwipeDirection? _direction;
		bool _dragging;
		bool _rebuilding;

		sealed class SwipeSide
		{
			public SwipeSide(Gtk.Box box) => Box = box;

			public Gtk.Box Box { get; }

			public ISwipeItems? Items { get; set; }

			public List<(ISwipeItem Item, Gtk.Widget Widget)> Visible { get; } = new();

			public List<Action> Cleanup { get; } = new();
		}

		protected override Gtk.Box CreatePlatformView()
		{
			var box = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			box.AddCssClass("maui-swipeview");

			_surface = LayoutPanel.NewWithProperties([]);
			_surface.SetOverflow(Gtk.Overflow.Hidden);
			_surface.SetHexpand(true);
			_surface.SetVexpand(true);

			foreach (var direction in Directions)
			{
				var sideBox = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
				sideBox.SetHomogeneous(false);
				sideBox.SetVisible(false);
				_surface.AddChild(sideBox);
				_sides[direction] = new SwipeSide(sideBox);
			}

			// The content is added last so it is drawn above the swipe items.
			_content = new HostedContentPanel();
			_surface.AddChild(_content.Panel);

			box.Append(_surface);
			return box;
		}

		protected override void ConnectHandler(Gtk.Box platformView)
		{
			base.ConnectHandler(platformView);

			_drag = Gtk.GestureDrag.New();
			_drag.SetPropagationPhase(Gtk.PropagationPhase.Capture);
			_drag.OnDragBegin += OnDragBegin;
			_drag.OnDragUpdate += OnDragUpdate;
			_drag.OnDragEnd += OnDragEnd;
			platformView.AddController(_drag);

			if (_content is not null)
			{
				_contentClick = Gtk.GestureClick.New();
				_contentClick.SetPropagationPhase(Gtk.PropagationPhase.Capture);
				_contentClick.OnPressed += OnContentPressed;
				_content.Panel.AddController(_contentClick);
			}
		}

		protected override void DisconnectHandler(Gtk.Box platformView)
		{
			if (_drag is not null)
			{
				_drag.OnDragBegin -= OnDragBegin;
				_drag.OnDragUpdate -= OnDragUpdate;
				_drag.OnDragEnd -= OnDragEnd;
				platformView.RemoveController(_drag);
				_drag = null;
			}

			if (_contentClick is not null && _content is not null)
			{
				_contentClick.OnPressed -= OnContentPressed;
				_content.Panel.RemoveController(_contentClick);
				_contentClick = null;
			}

			foreach (var side in _sides.Values)
				ClearSide(side);

			_content?.Clear();
			_offset = 0;
			_direction = null;

			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			var view = VirtualView;
			if (view is null || _content is null)
				return Size.Zero;

			var measured = _content.Measure(widthConstraint, heightConstraint);

			return new Size(
				ResolveLength(measured.Width, view.Width, view.MinimumWidth, view.MaximumWidth, widthConstraint),
				ResolveLength(measured.Height, view.Height, view.MinimumHeight, view.MaximumHeight, heightConstraint));
		}

		public override void PlatformArrange(Rect rect)
		{
			base.PlatformArrange(rect);

			_size = rect.Size;
			_surface?.SetSizeRequest((int)Math.Ceiling(rect.Width), (int)Math.Ceiling(rect.Height));
			_content?.Arrange(rect.Size);

			if (_direction is SwipeDirection direction && _offset != 0)
				_offset = Math.Sign(_offset) * Math.Min(Math.Abs(_offset), GetMaximumOffset(direction));

			ApplyOffset();
		}

		public static void MapContent(ISwipeViewHandler handler, ISwipeView view)
		{
			_ = handler.MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			if (handler is SwipeViewHandler { _content: { } content })
			{
				content.SetView(view.PresentedContent, handler.MauiContext);
				view.InvalidateMeasure();
			}
		}

		public static void MapSwipeTransitionMode(ISwipeViewHandler handler, ISwipeView swipeView)
		{
			if (handler is SwipeViewHandler swipeViewHandler)
				swipeViewHandler.ApplyOffset();
		}

		public static void MapRequestOpen(ISwipeViewHandler handler, ISwipeView swipeView, object? args)
		{
			if (args is not SwipeViewOpenRequest request || handler is not SwipeViewHandler swipeViewHandler)
				return;

			var direction = request.OpenSwipeItem switch
			{
				OpenSwipeItem.LeftItems => SwipeDirection.Right,
				OpenSwipeItem.RightItems => SwipeDirection.Left,
				OpenSwipeItem.TopItems => SwipeDirection.Down,
				_ => SwipeDirection.Up,
			};

			if (swipeViewHandler.GetRevealSize(direction) > 0)
				swipeViewHandler.Open(direction);
		}

		public static void MapRequestClose(ISwipeViewHandler handler, ISwipeView swipeView, object? args)
		{
			if (args is SwipeViewCloseRequest && handler is SwipeViewHandler swipeViewHandler)
				swipeViewHandler.Close();
		}

		public static void MapLeftItems(ISwipeViewHandler handler, ISwipeView view) =>
			(handler as SwipeViewHandler)?.UpdateSide(SwipeDirection.Right, view.LeftItems);

		public static void MapTopItems(ISwipeViewHandler handler, ISwipeView view) =>
			(handler as SwipeViewHandler)?.UpdateSide(SwipeDirection.Down, view.TopItems);

		public static void MapRightItems(ISwipeViewHandler handler, ISwipeView view) =>
			(handler as SwipeViewHandler)?.UpdateSide(SwipeDirection.Left, view.RightItems);

		public static void MapBottomItems(ISwipeViewHandler handler, ISwipeView view) =>
			(handler as SwipeViewHandler)?.UpdateSide(SwipeDirection.Up, view.BottomItems);

		/// <summary>
		/// Rebuilds the swipe items of the swipe view that owns <paramref name="item"/>, for example
		/// after the item's visibility or content changed.
		/// </summary>
		internal static void InvalidateSwipeItems(ISwipeItem item)
		{
			for (var parent = item.Parent; parent is not null; parent = parent.Parent)
			{
				if (parent is ISwipeView swipeView)
				{
					if (swipeView.Handler is SwipeViewHandler handler)
					{
						handler.UpdateSide(SwipeDirection.Right, swipeView.LeftItems);
						handler.UpdateSide(SwipeDirection.Down, swipeView.TopItems);
						handler.UpdateSide(SwipeDirection.Left, swipeView.RightItems);
						handler.UpdateSide(SwipeDirection.Up, swipeView.BottomItems);
					}

					return;
				}
			}
		}

		void UpdateSide(SwipeDirection direction, ISwipeItems? items)
		{
			if (_rebuilding || MauiContext is null || !_sides.TryGetValue(direction, out var side))
				return;

			_rebuilding = true;
			try
			{
				ClearSide(side);
				side.Items = items;

				if (items is null)
					return;

				side.Box.SetHomogeneous(direction is SwipeDirection.Up or SwipeDirection.Down);

				foreach (var item in items)
				{
					if (item is ISwipeItemMenuItem { Visibility: not Visibility.Visible } or IView { Visibility: not Visibility.Visible })
						continue;

					if (item.ToHandler(MauiContext).PlatformView is not Gtk.Widget widget)
						continue;

					widget.Unparent();
					side.Box.Append(widget);
					side.Visible.Add((item, widget));

					var swipeItem = item;
					var swipeItems = items;
					if (widget is Gtk.Button button)
					{
						void OnItemClicked(Gtk.Button sender, EventArgs args) => OnItemInvoked(swipeItems);
						button.OnClicked += OnItemClicked;
						side.Cleanup.Add(() => button.OnClicked -= OnItemClicked);
					}
					else
					{
						var click = Gtk.GestureClick.New();
						void OnItemReleased(Gtk.GestureClick sender, Gtk.GestureClick.ReleasedSignalArgs args) => OnItemInvoked(swipeItems);
						click.OnReleased += OnItemReleased;
						widget.AddController(click);
						side.Cleanup.Add(() =>
						{
							click.OnReleased -= OnItemReleased;
							widget.RemoveController(click);
						});
					}
				}
			}
			finally
			{
				_rebuilding = false;
			}

			if (_direction == direction && GetRevealSize(direction) <= 0)
				Close();
			else
				ApplyOffset();
		}

		static void ClearSide(SwipeSide side)
		{
			foreach (var cleanup in side.Cleanup)
				cleanup();

			side.Cleanup.Clear();
			side.Visible.Clear();
			side.Items = null;

			while (side.Box.GetFirstChild() is Gtk.Widget child)
				side.Box.Remove(child);
		}

		void OnItemInvoked(ISwipeItems items)
		{
			if (items.SwipeBehaviorOnInvoked != SwipeBehaviorOnInvoked.RemainOpen)
				Close();
		}

		void OnContentPressed(Gtk.GestureClick sender, Gtk.GestureClick.PressedSignalArgs args)
		{
			if (_direction is null || _offset == 0)
				return;

			Close();
			sender.SetState(Gtk.EventSequenceState.Claimed);
		}

		void OnDragBegin(Gtk.GestureDrag sender, Gtk.GestureDrag.DragBeginSignalArgs args)
		{
			_dragging = false;
			_dragStartOffset = _offset;
		}

		void OnDragUpdate(Gtk.GestureDrag sender, Gtk.GestureDrag.DragUpdateSignalArgs args)
		{
			if (VirtualView is not ISwipeView swipeView || !swipeView.IsEnabled)
				return;

			if (!_dragging)
			{
				if (Math.Max(Math.Abs(args.OffsetX), Math.Abs(args.OffsetY)) < DragStartDistance)
					return;

				var direction = _direction ?? (Math.Abs(args.OffsetX) >= Math.Abs(args.OffsetY)
					? (args.OffsetX > 0 ? SwipeDirection.Right : SwipeDirection.Left)
					: (args.OffsetY > 0 ? SwipeDirection.Down : SwipeDirection.Up));

				if (GetRevealSize(direction) <= 0)
					return;

				_direction = direction;
				_dragging = true;
				sender.SetState(Gtk.EventSequenceState.Claimed);
				swipeView.SwipeStarted(new SwipeViewSwipeStarted(direction));
			}

			if (_direction is not SwipeDirection current)
				return;

			var delta = IsHorizontal(current) ? args.OffsetX : args.OffsetY;
			var sign = GetSign(current);
			var magnitude = Math.Clamp((_dragStartOffset + delta) * sign, 0, GetMaximumOffset(current));

			_offset = magnitude * sign;
			ApplyOffset();
			swipeView.SwipeChanging(new SwipeViewSwipeChanging(current, _offset));
		}

		void OnDragEnd(Gtk.GestureDrag sender, Gtk.GestureDrag.DragEndSignalArgs args)
		{
			if (!_dragging)
				return;

			_dragging = false;

			if (_direction is not SwipeDirection direction || VirtualView is not ISwipeView swipeView)
				return;

			var reveal = GetRevealSize(direction);
			var side = _sides[direction];
			var mode = side.Items?.Mode ?? SwipeMode.Reveal;
			// Like iOS/Android, Execute triggers once the drag passes 60% of the revealed items rather than
			// 60% of the whole row, which on wide desktop rows was practically unreachable.
			var threshold = swipeView.Threshold > 0
				? Math.Min(swipeView.Threshold, reveal)
				: mode == SwipeMode.Execute ? reveal * 0.6 : reveal * 0.5;

			if (reveal <= 0 || Math.Abs(_offset) < threshold)
			{
				Close();
				return;
			}

			if (mode == SwipeMode.Execute)
			{
				Close();

				foreach (var (item, _) in side.Visible)
				{
					if (item is IMenuElement { IsEnabled: false } or ISwipeItemView { IsEnabled: false })
						continue;

					item.OnInvoked();
					break;
				}

				return;
			}

			Open(direction);
		}

		void Open(SwipeDirection direction)
		{
			if (_direction is SwipeDirection previous && previous != direction)
				Close();

			_direction = direction;
			_offset = GetSign(direction) * GetRevealSize(direction);
			ApplyOffset();

			if (VirtualView is ISwipeView swipeView)
			{
				swipeView.IsOpen = true;
				swipeView.SwipeEnded(new SwipeViewSwipeEnded(direction, true));
			}
		}

		void Close()
		{
			var direction = _direction;
			_offset = 0;
			_direction = null;
			ApplyOffset();

			if (VirtualView is ISwipeView swipeView)
			{
				swipeView.IsOpen = false;

				if (direction is SwipeDirection closed)
					swipeView.SwipeEnded(new SwipeViewSwipeEnded(closed, false));
			}
		}

		static bool IsHorizontal(SwipeDirection direction) =>
			direction is SwipeDirection.Left or SwipeDirection.Right;

		static int GetSign(SwipeDirection direction) =>
			direction is SwipeDirection.Right or SwipeDirection.Down ? 1 : -1;

		double GetAxisLength(SwipeDirection direction) =>
			IsHorizontal(direction) ? _size.Width : _size.Height;

		double GetMaximumOffset(SwipeDirection direction) =>
			_sides[direction].Items?.Mode == SwipeMode.Execute
				? Math.Max(GetAxisLength(direction), GetRevealSize(direction))
				: GetRevealSize(direction);

		double GetRevealSize(SwipeDirection direction)
		{
			if (!_sides.TryGetValue(direction, out var side) || side.Visible.Count == 0)
				return 0;

			if (IsHorizontal(direction))
			{
				double total = 0;
				foreach (var (item, widget) in side.Visible)
					total += MeasureItemWidth(item, widget);

				return Math.Min(total, _size.Width);
			}

			double height = 0;
			var itemWidth = _size.Width / side.Visible.Count;
			foreach (var (item, widget) in side.Visible)
				height = Math.Max(height, MeasureItemHeight(item, widget, itemWidth));

			return Math.Min(height, _size.Height);
		}

		double MeasureItemWidth(ISwipeItem item, Gtk.Widget widget)
		{
			if (item is IView view)
				return view.Measure(double.PositiveInfinity, _size.Height).Width;

			widget.Measure(Gtk.Orientation.Horizontal, -1, out _, out var natural, out _, out _);
			return Math.Max(natural, MinimumItemWidth);
		}

		static double MeasureItemHeight(ISwipeItem item, Gtk.Widget widget, double width)
		{
			if (item is IView view)
				return view.Measure(width, double.PositiveInfinity).Height;

			widget.Measure(Gtk.Orientation.Vertical, (int)width, out _, out var natural, out _, out _);
			return Math.Max(natural, MinimumItemHeight);
		}

		void ApplyOffset()
		{
			if (_surface is null || _content is null || _size.Width <= 0 || _size.Height <= 0)
				return;

			var horizontalOffset = _direction is SwipeDirection d && IsHorizontal(d) ? _offset : 0;
			var verticalOffset = _direction is SwipeDirection v && !IsHorizontal(v) ? _offset : 0;
			_surface.ArrangeChild(_content.Panel, new Rect(horizontalOffset, verticalOffset, _size.Width, _size.Height));

			var drag = VirtualView?.SwipeTransitionMode == SwipeTransitionMode.Drag;

			foreach (var (direction, side) in _sides)
			{
				var magnitude = Math.Abs(_offset);
				if (_direction != direction || magnitude <= 0)
				{
					side.Box.SetVisible(false);
					continue;
				}

				var reveal = GetRevealSize(direction);
				var length = Math.Max(reveal, magnitude);
				var bounds = direction switch
				{
					SwipeDirection.Right => new Rect(drag ? magnitude - length : 0, 0, length, _size.Height),
					SwipeDirection.Left => new Rect(drag ? _size.Width - magnitude : _size.Width - length, 0, length, _size.Height),
					SwipeDirection.Down => new Rect(0, drag ? magnitude - length : 0, _size.Width, length),
					_ => new Rect(0, drag ? _size.Height - magnitude : _size.Height - length, _size.Width, length),
				};

				ArrangeItems(direction, side, bounds.Size, reveal);
				side.Box.SetVisible(true);
				_surface.ArrangeChild(side.Box, bounds);
			}
		}

		void ArrangeItems(SwipeDirection direction, SwipeSide side, Size bounds, double reveal)
		{
			var count = side.Visible.Count;
			if (count == 0)
				return;

			// Execute-mode swipes past the reveal size stretch the items to fill the uncovered area.
			var scale = IsHorizontal(direction) && reveal > 0 ? bounds.Width / reveal : 1;

			foreach (var (item, widget) in side.Visible)
			{
				var width = IsHorizontal(direction) ? MeasureItemWidth(item, widget) * scale : bounds.Width / count;
				var height = bounds.Height;

				widget.SetSizeRequest((int)Math.Floor(width), (int)Math.Floor(height));

				if (item is IView view)
				{
					view.Measure(width, height);
					view.Arrange(new Rect(0, 0, width, height));
				}
			}
		}
	}
}
