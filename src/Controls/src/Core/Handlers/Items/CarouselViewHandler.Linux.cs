#nullable disable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.Handlers.Items
{
	public partial class CarouselViewHandler : ItemsViewHandler<CarouselView>
	{
		Gtk.Stack _stack;
		readonly List<string> _pageNames = new();
		readonly List<View> _pageViews = new();
		readonly List<AllocationObserver> _pageObservers = new();
		readonly List<object> _items = new();
		INotifyCollectionChanged _observedCollection;
		int _currentPosition;
		bool _isVertical;
		bool _isSwipeEnabled = true;

		protected override Gtk.Widget CreatePlatformView()
		{
			var outer = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			outer.SetVexpand(true);
			outer.SetHexpand(true);

			_stack = Gtk.Stack.New();
			_stack.SetTransitionType(Gtk.StackTransitionType.SlideLeft);
			_stack.SetTransitionDuration(250);
			_stack.SetVexpand(true);
			_stack.SetHexpand(true);
			outer.Append(_stack);
			return outer;
		}

		protected override void ConnectHandler(Gtk.Widget platformView)
		{
			base.ConnectHandler(platformView);
			var drag = Gtk.GestureDrag.New();
			drag.OnDragUpdate += (_, args) => OnDragUpdate(args.OffsetX, args.OffsetY);
			drag.OnDragEnd += (_, args) => OnDragEnd(args.OffsetX, args.OffsetY);
			platformView.AddController(drag);
		}

		protected override void DisconnectHandler(Gtk.Widget platformView)
		{
			ObserveCollection(null);
			ClearPages();
			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			var view = VirtualView;
			double width = view is not null && view.WidthRequest >= 0 ? view.WidthRequest : widthConstraint;
			double height = view is not null && view.HeightRequest >= 0 ? view.HeightRequest : heightConstraint;
			if (double.IsInfinity(width))
				width = 300;
			if (double.IsInfinity(height))
				height = 200;
			return new Size(Math.Min(width, widthConstraint), Math.Min(height, heightConstraint));
		}

		internal override void UpdateItemsSource() => PopulateItems();

		internal override void UpdateItemTemplate() => PopulateItems();

		internal override void UpdateEmptyView()
		{
			if (_items.Count == 0)
				PopulateItems();
		}

		internal override void UpdateScrollBarVisibility()
		{
		}

		const double DragStartDistance = 8;
		const double SwipeDistance = 40;

		void OnDragUpdate(double offsetX, double offsetY)
		{
			if (_isSwipeEnabled && VirtualView is CarouselView { IsDragging: false } carousel
				&& Math.Abs(_isVertical ? offsetY : offsetX) >= DragStartDistance)
				carousel.SetIsDragging(true);
		}

		// Like SwipeGestureRecognizer, the page changes on the drag distance along the carousel axis,
		// not on release velocity, which is zero when the pointer pauses before release.
		void OnDragEnd(double offsetX, double offsetY)
		{
			if (VirtualView is not CarouselView carousel)
				return;

			if (carousel.IsDragging)
				carousel.SetIsDragging(false);

			double along = _isVertical ? offsetY : offsetX;
			double across = _isVertical ? offsetX : offsetY;
			if (!_isSwipeEnabled || _items.Count == 0 || Math.Abs(along) < SwipeDistance || Math.Abs(along) < Math.Abs(across))
				return;

			int newPosition = along < 0 ? _currentPosition + 1 : _currentPosition - 1;
			newPosition = carousel.Loop
				? ((newPosition % _items.Count) + _items.Count) % _items.Count
				: Math.Clamp(newPosition, 0, _items.Count - 1);

			if (newPosition != _currentPosition)
				carousel.Position = newPosition;
		}

		void ObserveCollection(object itemsSource)
		{
			if (ReferenceEquals(_observedCollection, itemsSource))
				return;

			if (_observedCollection is not null)
				_observedCollection.CollectionChanged -= OnCollectionChanged;

			_observedCollection = itemsSource as INotifyCollectionChanged;

			if (_observedCollection is not null)
				_observedCollection.CollectionChanged += OnCollectionChanged;
		}

		void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
		{
			if (VirtualView is not CarouselView carousel)
				return;

			int? preferredPosition = null;
			if (e.Action == NotifyCollectionChangedAction.Add
				&& carousel.ItemsUpdatingScrollMode == ItemsUpdatingScrollMode.KeepLastItemInView)
				preferredPosition = int.MaxValue;
			else if (e.Action == NotifyCollectionChangedAction.Reset)
				preferredPosition = 0;

			PopulateItems(preferredPosition);
		}

		// Rebuilds the pages and, like the other platforms, keeps the current item selected when it
		// survives the change; otherwise the position is kept within the new item range.
		void PopulateItems() => PopulateItems(null);

		void PopulateItems(int? preferredPosition)
		{
			if (_stack is null || VirtualView is not CarouselView carousel)
				return;

			ObserveCollection(carousel.ItemsSource);
			var previousItem = carousel.CurrentItem;
			ClearPages();

			if (carousel.ItemsSource is IEnumerable items)
			{
				foreach (var item in items)
				{
					var name = $"page_{_items.Count}";
					_items.Add(item);
					_pageNames.Add(name);
					_stack.AddNamed(CreatePage(carousel, item), name);
				}
			}

			if (_items.Count == 0)
			{
				_currentPosition = 0;
				if (CreateEmptyPage(carousel) is Gtk.Widget emptyPage)
					_stack.AddNamed(emptyPage, "empty");
				if (carousel.CurrentItem is not null)
					carousel.CurrentItem = null;
				if (carousel.Position != 0)
					carousel.Position = 0;
				return;
			}

			int position;
			if (preferredPosition is int preferred)
				position = preferred;
			else if (previousItem is not null && _items.IndexOf(previousItem) is int index && index >= 0)
				position = index;
			else
				position = carousel.Position;

			_currentPosition = Math.Clamp(position, 0, _items.Count - 1);
			_stack.SetVisibleChildFull(_pageNames[_currentPosition], Gtk.StackTransitionType.None);

			if (carousel.Position != _currentPosition)
				carousel.Position = _currentPosition;
			UpdateCurrentItem(carousel);
		}

		void UpdateCurrentItem(CarouselView carousel)
		{
			if (_currentPosition < 0 || _currentPosition >= _items.Count)
				return;

			var item = _items[_currentPosition];
			if (!Equals(carousel.CurrentItem, item))
				carousel.CurrentItem = item;
		}

		Gtk.Widget CreateEmptyPage(CarouselView carousel)
		{
			var emptyView = carousel.EmptyView;
			var template = carousel.EmptyViewTemplate;

			if (emptyView is View view)
				return CreateViewPage(carousel, view, null);

			if (template is not null)
			{
				var selected = template is DataTemplateSelector selector ? selector.SelectTemplate(emptyView, carousel) : template;
				if (selected?.CreateContent() is View templated)
					return CreateViewPage(carousel, templated, emptyView);
			}

			if (emptyView is not null)
				return CreateLabelPage(emptyView.ToString());

			return null;
		}

		Gtk.Widget CreatePage(CarouselView carousel, object item)
		{
			var template = carousel.ItemTemplate is DataTemplateSelector selector
				? selector.SelectTemplate(item, carousel)
				: carousel.ItemTemplate;

			if (template?.CreateContent() is View view)
				return CreateViewPage(carousel, view, item);

			return CreateLabelPage(item?.ToString() ?? string.Empty);
		}

		Gtk.Widget CreateViewPage(CarouselView carousel, View view, object bindingContext)
		{
			var page = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			page.SetVexpand(true);
			page.SetHexpand(true);

			if (bindingContext is not null)
				view.BindingContext = bindingContext;
			carousel.AddLogicalChild(view);
			_pageViews.Add(view);
			var widget = view.ToPlatform(MauiContext);
			LayoutPanel.MarkExternallyManaged(widget);
			widget.SetHexpand(true);
			widget.SetVexpand(true);
			page.Append(widget);
			_pageObservers.Add(new AllocationObserver(page, (width, height) =>
			{
				if (width <= 0 || height <= 0)
					return;
				var mauiView = (IView)view;
				mauiView.Measure(width, height);
				mauiView.Arrange(new Rect(0, 0, width, height));
			}, MauiContext.CreateLogger<CarouselViewHandler>()));

			return page;
		}

		static Gtk.Widget CreateLabelPage(string text)
		{
			var page = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			page.SetVexpand(true);
			page.SetHexpand(true);
			var label = Gtk.Label.New(text);
			label.SetWrap(true);
			label.SetHalign(Gtk.Align.Center);
			label.SetValign(Gtk.Align.Center);
			label.SetVexpand(true);
			page.Append(label);
			return page;
		}

		void ClearPages()
		{
			foreach (var observer in _pageObservers)
				observer.Dispose();
			_pageObservers.Clear();

			if (VirtualView is CarouselView carousel)
			{
				foreach (var view in _pageViews)
				{
					carousel.RemoveLogicalChild(view);
					view.Handler?.DisconnectHandler();
				}
			}
			_pageViews.Clear();
			_pageNames.Clear();
			_items.Clear();

			while (_stack?.GetFirstChild() is Gtk.Widget child)
				_stack.Remove(child);
		}

		void ShowCurrentPage()
		{
			if (_stack is null || _pageNames.Count == 0)
				return;
			_stack.SetVisibleChildName(_pageNames[Math.Clamp(_currentPosition, 0, _pageNames.Count - 1)]);
		}

		void SetPosition(int position)
		{
			if (_stack is not null && position != _currentPosition)
			{
				bool forward = position > _currentPosition;
				_stack.SetTransitionType(VirtualView is { AnimatePositionChanges: false }
					? Gtk.StackTransitionType.None
					: _isVertical
					? (forward ? Gtk.StackTransitionType.SlideUp : Gtk.StackTransitionType.SlideDown)
					: (forward ? Gtk.StackTransitionType.SlideLeft : Gtk.StackTransitionType.SlideRight));
			}
			_currentPosition = position;
			ShowCurrentPage();
		}

		public static void MapCurrentItem(CarouselViewHandler handler, CarouselView carouselView)
		{
			if (carouselView.CurrentItem is null)
				return;

			int index = handler._items.IndexOf(carouselView.CurrentItem);
			if (index >= 0 && carouselView.Position != index)
				carouselView.Position = index;
		}

		public static void MapPosition(CarouselViewHandler handler, CarouselView carouselView)
		{
			if (handler._items.Count == 0)
				return;

			handler.SetPosition(Math.Clamp(carouselView.Position, 0, handler._items.Count - 1));
			handler.UpdateCurrentItem(carouselView);
		}

		public static void MapIsBounceEnabled(CarouselViewHandler handler, CarouselView carouselView)
		{
		}

		public static void MapIsSwipeEnabled(CarouselViewHandler handler, CarouselView carouselView)
		{
			handler._isSwipeEnabled = carouselView.IsSwipeEnabled;
		}

		public static void MapPeekAreaInsets(CarouselViewHandler handler, CarouselView carouselView)
		{
			if (handler._stack is null)
				return;
			var insets = carouselView.PeekAreaInsets;
			handler._stack.SetMarginStart((int)insets.Left);
			handler._stack.SetMarginEnd((int)insets.Right);
			handler._stack.SetMarginTop((int)insets.Top);
			handler._stack.SetMarginBottom((int)insets.Bottom);
		}

		public static void MapLoop(CarouselViewHandler handler, CarouselView carouselView)
		{
		}

		public static void MapItemsLayout(CarouselViewHandler handler, CarouselView carouselView)
		{
			handler._isVertical = carouselView.ItemsLayout is LinearItemsLayout { Orientation: ItemsLayoutOrientation.Vertical };
		}
	}
}
