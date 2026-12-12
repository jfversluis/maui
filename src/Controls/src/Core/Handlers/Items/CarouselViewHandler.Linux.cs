#nullable disable
using System;
using System.Collections;
using System.Collections.Generic;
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
			var swipe = Gtk.GestureSwipe.New();
			swipe.OnSwipe += OnSwipe;
			platformView.AddController(swipe);
		}

		protected override void DisconnectHandler(Gtk.Widget platformView)
		{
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

		internal override void UpdateScrollBarVisibility()
		{
		}

		void OnSwipe(Gtk.GestureSwipe sender, Gtk.GestureSwipe.SwipeSignalArgs args)
		{
			if (!_isSwipeEnabled || _pageNames.Count == 0 || VirtualView is not CarouselView carousel)
				return;

			int newPosition = _isVertical
				? (args.VelocityY < 0 ? _currentPosition + 1 : _currentPosition - 1)
				: (args.VelocityX < 0 ? _currentPosition + 1 : _currentPosition - 1);

			newPosition = carousel.Loop
				? ((newPosition % _pageNames.Count) + _pageNames.Count) % _pageNames.Count
				: Math.Clamp(newPosition, 0, _pageNames.Count - 1);

			if (newPosition != _currentPosition)
				carousel.Position = newPosition;
		}

		void PopulateItems()
		{
			if (_stack is null || VirtualView is not CarouselView carousel)
				return;

			ClearPages();

			if (carousel.ItemsSource is IEnumerable items)
			{
				int index = 0;
				foreach (var item in items)
				{
					var name = $"page_{index++}";
					_pageNames.Add(name);
					_stack.AddNamed(CreatePage(carousel, item), name);
				}
			}

			_currentPosition = Math.Clamp(carousel.Position, 0, Math.Max(0, _pageNames.Count - 1));
			ShowCurrentPage();
		}

		Gtk.Widget CreatePage(CarouselView carousel, object item)
		{
			var page = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			page.SetVexpand(true);
			page.SetHexpand(true);

			var template = carousel.ItemTemplate is DataTemplateSelector selector
				? selector.SelectTemplate(item, carousel)
				: carousel.ItemTemplate;

			if (template?.CreateContent() is View view)
			{
				view.BindingContext = item;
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
			}
			else
			{
				var label = Gtk.Label.New(item?.ToString() ?? string.Empty);
				label.SetWrap(true);
				label.SetHalign(Gtk.Align.Center);
				label.SetValign(Gtk.Align.Center);
				label.SetVexpand(true);
				page.Append(label);
			}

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
				_stack.SetTransitionType(_isVertical
					? (forward ? Gtk.StackTransitionType.SlideUp : Gtk.StackTransitionType.SlideDown)
					: (forward ? Gtk.StackTransitionType.SlideLeft : Gtk.StackTransitionType.SlideRight));
			}
			_currentPosition = position;
			ShowCurrentPage();
		}

		public static void MapCurrentItem(CarouselViewHandler handler, CarouselView carouselView)
		{
			if (carouselView.CurrentItem is null || carouselView.ItemsSource is not IEnumerable items)
				return;

			int index = 0;
			foreach (var item in items)
			{
				if (Equals(item, carouselView.CurrentItem))
				{
					if (carouselView.Position != index)
						carouselView.Position = index;
					return;
				}
				index++;
			}
		}

		public static void MapPosition(CarouselViewHandler handler, CarouselView carouselView)
		{
			handler.SetPosition(carouselView.Position);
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
