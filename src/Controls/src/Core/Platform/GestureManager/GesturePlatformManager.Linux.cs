using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Controls.Platform
{
	class GesturePlatformManager : IGesturePlatformManager
	{
		readonly List<Gtk.EventController> _controllers = new();
		readonly IViewHandler _handler;
		INotifyCollectionChanged? _gestureRecognizers;
		Gtk.Widget? _widget;
		View? _view;
		bool _disposed;

		public GesturePlatformManager(IViewHandler handler)
		{
			_handler = handler ?? throw new ArgumentNullException(nameof(handler));
			_view = handler.VirtualView as View;
			_widget = handler.ContainerView as Gtk.Widget ?? handler.PlatformView as Gtk.Widget;

			if (_view is null || _widget is null)
				return;

			_gestureRecognizers = _view.GestureRecognizers as INotifyCollectionChanged;
			if (_gestureRecognizers is not null)
				_gestureRecognizers.CollectionChanged += OnGestureRecognizersChanged;

			UpdateGestures();
		}

		public void Dispose()
		{
			if (_disposed)
				return;

			_disposed = true;
			if (_gestureRecognizers is not null)
				_gestureRecognizers.CollectionChanged -= OnGestureRecognizersChanged;
			_gestureRecognizers = null;

			ClearControllers();
			_widget = null;
			_view = null;
		}

		void OnGestureRecognizersChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
			UpdateGestures();

		void ClearControllers()
		{
			if (_widget is not null)
			{
				foreach (var controller in _controllers)
					_widget.RemoveController(controller);
			}

			_controllers.Clear();
		}

		void UpdateGestures()
		{
			if (_disposed || _widget is null || _view is null)
				return;

			ClearControllers();

			foreach (var recognizer in _view.GestureRecognizers)
			{
				switch (recognizer)
				{
					case TapGestureRecognizer tap:
						AddTap(_view, tap);
						break;
					case PanGestureRecognizer pan:
						AddPan(_view, pan);
						break;
					case PointerGestureRecognizer pointer:
						AddPointer(_view, pointer);
						break;
					case SwipeGestureRecognizer swipe:
						AddSwipe(_view, swipe);
						break;
					case PinchGestureRecognizer pinch:
						AddPinch(_view, pinch);
						break;
				}
			}
		}

		void Add(Gtk.EventController controller)
		{
			_widget!.AddController(controller);
			_controllers.Add(controller);
		}

		void AddTap(View view, TapGestureRecognizer recognizer)
		{
			var gesture = Gtk.GestureClick.New();
			gesture.SetButton(0);
			gesture.OnReleased += (_, args) =>
			{
				if (args.NPress != recognizer.NumberOfTapsRequired)
					return;
				if (!recognizer.Buttons.HasFlag(ToButtonsMask(gesture.GetCurrentButton())))
					return;

				var x = args.X;
				var y = args.Y;
				recognizer.SendTapped(view, _ => new Point(x, y));
			};
			Add(gesture);
		}

		void AddPan(View view, PanGestureRecognizer recognizer)
		{
			var gesture = Gtk.GestureDrag.New();
			var controller = (IPanGestureController)recognizer;
			var gestureId = 0;

			gesture.OnDragBegin += (_, _) => controller.SendPanStarted(view, ++gestureId);
			gesture.OnDragUpdate += (_, args) => controller.SendPan(view, args.OffsetX, args.OffsetY, gestureId);
			gesture.OnDragEnd += (_, _) => controller.SendPanCompleted(view, gestureId);
			gesture.OnCancel += (_, _) => controller.SendPanCanceled(view, gestureId);
			Add(gesture);
		}

		void AddPointer(View view, PointerGestureRecognizer recognizer)
		{
			var motion = Gtk.EventControllerMotion.New();
			motion.OnEnter += (_, args) =>
			{
				var position = new Point(args.X, args.Y);
				recognizer.SendPointerEntered(view, _ => position);
			};
			motion.OnMotion += (_, args) =>
			{
				var position = new Point(args.X, args.Y);
				recognizer.SendPointerMoved(view, _ => position);
			};
			motion.OnLeave += (_, _) => recognizer.SendPointerExited(view, _ => null);
			Add(motion);

			var click = Gtk.GestureClick.New();
			click.SetButton(0);
			click.OnPressed += (_, args) =>
			{
				var position = new Point(args.X, args.Y);
				recognizer.SendPointerPressed(view, _ => position, null, ToButtonsMask(click.GetCurrentButton()));
			};
			click.OnReleased += (_, args) =>
			{
				var position = new Point(args.X, args.Y);
				recognizer.SendPointerReleased(view, _ => position, null, ToButtonsMask(click.GetCurrentButton()));
			};
			Add(click);
		}

		void AddSwipe(View view, SwipeGestureRecognizer recognizer)
		{
			var gesture = Gtk.GestureSwipe.New();
			gesture.OnSwipe += (_, args) =>
			{
				var direction = Math.Abs(args.VelocityX) > Math.Abs(args.VelocityY)
					? args.VelocityX > 0 ? SwipeDirection.Right : SwipeDirection.Left
					: args.VelocityY > 0 ? SwipeDirection.Down : SwipeDirection.Up;

				if (recognizer.Direction.HasFlag(direction))
					recognizer.SendSwiped(view, direction);
			};
			Add(gesture);
		}

		void AddPinch(View view, PinchGestureRecognizer recognizer)
		{
			var gesture = Gtk.GestureZoom.New();
			var controller = (IPinchGestureController)recognizer;
			var previousScale = 1.0;

			gesture.OnBegin += (_, _) =>
			{
				previousScale = 1.0;
				controller.SendPinchStarted(view, GetCenter(gesture, view));
			};
			gesture.OnScaleChanged += (_, args) =>
			{
				var delta = previousScale > 0 ? args.Scale / previousScale : 1.0;
				previousScale = args.Scale;
				controller.SendPinch(view, delta, GetCenter(gesture, view));
			};
			gesture.OnEnd += (_, _) => controller.SendPinchEnded(view);
			gesture.OnCancel += (_, _) => controller.SendPinchCanceled(view);
			Add(gesture);
		}

		static Point GetCenter(Gtk.GestureZoom gesture, View view)
		{
			if (!gesture.GetBoundingBoxCenter(out var x, out var y) || view.Width <= 0 || view.Height <= 0)
				return new Point(0.5, 0.5);

			return new Point(x / view.Width, y / view.Height);
		}

		static ButtonsMask ToButtonsMask(uint button) =>
			button == 3 ? ButtonsMask.Secondary : ButtonsMask.Primary;
	}
}
