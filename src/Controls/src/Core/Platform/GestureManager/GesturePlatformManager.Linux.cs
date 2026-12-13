using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Controls.Platform
{
	class GesturePlatformManager : IGesturePlatformManager
	{
		// GTK transfers only the text payload; MAUI's DataPackage (with its Properties)
		// is shared in-process with the drop target, as on the other platforms.
		static DataPackage? s_dragData;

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
					case DragGestureRecognizer drag:
						AddDrag(_view, drag);
						break;
					case DropGestureRecognizer drop:
						AddDrop(_view, drop);
						break;
					case LongPressGestureRecognizer longPress:
						AddLongPress(_view, longPress);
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

				var widget = gesture.GetWidget();
				var x = args.X;
				var y = args.Y;
				recognizer.SendTapped(view, relativeTo => GetPosition(widget, x, y, relativeTo));
			};
			Add(gesture);
		}

		void AddLongPress(View view, LongPressGestureRecognizer recognizer)
		{
			var gesture = Gtk.GestureDrag.New();
			gesture.SetButton(Gdk.Constants.BUTTON_PRIMARY);
			uint timer = 0;
			var recognized = false;
			double startX = 0, startY = 0, offsetX = 0, offsetY = 0;

			Point? Position(IElement? relativeTo) =>
				GetPosition(gesture.GetWidget(), startX + offsetX, startY + offsetY, relativeTo);

			void StopTimer()
			{
				if (timer != 0)
					GLib.Functions.SourceRemove(timer);
				timer = 0;
			}

			void Finish(GestureStatus status)
			{
				StopTimer();
				if (recognized)
					recognizer.SendLongPressing(view, status, Position);
				recognized = false;
			}

			gesture.OnDragBegin += (_, args) =>
			{
				Finish(GestureStatus.Canceled);
				startX = args.StartX;
				startY = args.StartY;
				offsetX = offsetY = 0;
				timer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, (uint)Math.Max(0, recognizer.MinimumPressDuration), () =>
				{
					timer = 0;
					if (!view.IsEnabled)
						return false;

					recognized = true;
					// Claiming the sequence cancels competing gestures, so a tap does not also fire on release.
					gesture.SetState(Gtk.EventSequenceState.Claimed);
					recognizer.SendLongPressing(view, GestureStatus.Started, Position);
					recognizer.SendLongPressed(view, Position);
					return false;
				});
			};
			gesture.OnDragUpdate += (_, args) =>
			{
				offsetX = args.OffsetX;
				offsetY = args.OffsetY;
				if (Math.Sqrt(offsetX * offsetX + offsetY * offsetY) > recognizer.AllowableMovement)
					Finish(GestureStatus.Canceled);
				else if (recognized)
					recognizer.SendLongPressing(view, GestureStatus.Running, Position);
			};
			gesture.OnDragEnd += (_, _) => Finish(GestureStatus.Completed);
			gesture.OnCancel += (_, _) => Finish(GestureStatus.Canceled);
			Add(gesture);
		}

		void AddDrag(View view, DragGestureRecognizer recognizer)
		{
			var source = Gtk.DragSource.New();
			source.SetActions(Gdk.DragAction.Copy | Gdk.DragAction.Move);
			source.OnPrepare += (_, args) =>
			{
				var widget = source.GetWidget();
				if (!recognizer.CanDrag || widget is null)
					return null;

				var x = args.X;
				var y = args.Y;
				var dragArgs = recognizer.SendDragStarting(view, relativeTo => GetPosition(widget, x, y, relativeTo), new PlatformDragStartingEventArgs());
				if (dragArgs.Cancel)
					return null;

				s_dragData = dragArgs.Data;
				source.SetIcon(Gtk.WidgetPaintable.New(widget), (int)x, (int)y);
				return Gdk.ContentProvider.NewForValue(new GObject.Value(dragArgs.Data.Text ?? string.Empty));
			};
			source.OnDragEnd += (_, _) =>
			{
				s_dragData = null;
				recognizer.SendDropCompleted(new DropCompletedEventArgs(new PlatformDropCompletedEventArgs()));
			};
			Add(source);
		}

		void AddDrop(View view, DropGestureRecognizer recognizer)
		{
			var target = Gtk.DropTarget.New(GObject.Type.String, Gdk.DragAction.Copy | Gdk.DragAction.Move);
			double lastX = 0, lastY = 0;

			DragEventArgs CreateDragArgs(double x, double y)
			{
				var widget = target.GetWidget();
				return new DragEventArgs(s_dragData ?? new DataPackage(), relativeTo => GetPosition(widget, x, y, relativeTo), new PlatformDragEventArgs());
			}

			Gdk.DragAction DragOver(double x, double y)
			{
				lastX = x;
				lastY = y;
				if (!recognizer.AllowDrop)
					return 0;

				var dragArgs = CreateDragArgs(x, y);
				recognizer.SendDragOver(dragArgs);
				return ToDragAction(dragArgs.AcceptedOperation);
			}

			target.OnEnter += (_, args) => DragOver(args.X, args.Y);
			target.OnMotion += (_, args) => DragOver(args.X, args.Y);
			target.OnLeave += (_, _) =>
			{
				if (recognizer.AllowDrop)
					recognizer.SendDragLeave(CreateDragArgs(lastX, lastY));
			};
			target.OnDrop += (sender, args) =>
			{
				if (!recognizer.AllowDrop)
					return false;

				var package = s_dragData ?? new DataPackage { Text = args.Value.GetString() };
				var widget = target.GetWidget();
				var x = args.X;
				var y = args.Y;
				_ = recognizer.SendDrop(new DropEventArgs(package.View, relativeTo => GetPosition(widget, x, y, relativeTo), new PlatformDropEventArgs()));
				return true;
			};
			Add(target);
		}

		static Gdk.DragAction ToDragAction(DataPackageOperation operation) =>
			operation == DataPackageOperation.None ? 0 : Gdk.DragAction.Copy;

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
				var widget = motion.GetWidget();
				recognizer.SendPointerEntered(view, relativeTo => GetPosition(widget, args.X, args.Y, relativeTo));
			};
			motion.OnMotion += (_, args) =>
			{
				var widget = motion.GetWidget();
				recognizer.SendPointerMoved(view, relativeTo => GetPosition(widget, args.X, args.Y, relativeTo));
			};
			motion.OnLeave += (_, _) => recognizer.SendPointerExited(view, _ => null);
			Add(motion);

			var click = Gtk.GestureClick.New();
			click.SetButton(0);
			click.OnPressed += (_, args) =>
			{
				var widget = click.GetWidget();
				recognizer.SendPointerPressed(view, relativeTo => GetPosition(widget, args.X, args.Y, relativeTo), null, ToButtonsMask(click.GetCurrentButton()));
			};
			click.OnReleased += (_, args) =>
			{
				var widget = click.GetWidget();
				recognizer.SendPointerReleased(view, relativeTo => GetPosition(widget, args.X, args.Y, relativeTo), null, ToButtonsMask(click.GetCurrentButton()));
			};
			Add(click);
		}

		void AddSwipe(View view, SwipeGestureRecognizer recognizer)
		{
			// Like the other platforms, a swipe is the total translation exceeding Threshold, independent of release velocity.
			ISwipeGestureController controller = recognizer;
			var gesture = Gtk.GestureDrag.New();
			gesture.OnDragBegin += (_, _) => controller.SendSwipe(view, 0, 0);
			gesture.OnDragUpdate += (_, args) => controller.SendSwipe(view, args.OffsetX, args.OffsetY);
			gesture.OnDragEnd += (_, args) =>
			{
				controller.SendSwipe(view, args.OffsetX, args.OffsetY);
				controller.DetectSwipe(view, recognizer.Direction);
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

		/// <summary>
		/// Translates a point in <paramref name="source"/> coordinates to <paramref name="relativeTo"/>,
		/// or to the window content when <paramref name="relativeTo"/> is <see langword="null"/>.
		/// </summary>
		internal static Point? GetPosition(Gtk.Widget? source, double x, double y, IElement? relativeTo)
		{
			if (source is null)
				return null;

			var target = relativeTo is null
				? (source.GetRoot() as Gtk.Window)?.GetChild() ?? source.GetRoot() as Gtk.Widget
				: (relativeTo.Handler as IViewHandler)?.ContainerView as Gtk.Widget ?? relativeTo.Handler?.PlatformView as Gtk.Widget;

			if (target is null)
				return null;

			if (target == source)
				return new Point(x, y);

			var point = Graphene.Point.Alloc();
			point.Init((float)x, (float)y);
			if (!source.ComputePoint(target, point, out var result))
				return null;

			return new Point(result.X, result.Y);
		}

		static ButtonsMask ToButtonsMask(uint button) =>
			button == 3 ? ButtonsMask.Secondary : ButtonsMask.Primary;
	}
}
