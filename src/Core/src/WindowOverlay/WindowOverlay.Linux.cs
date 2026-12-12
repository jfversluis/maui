using System.Linq;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui
{
	public partial class WindowOverlay
	{
		Gtk.DrawingArea? _graphicsView;
		Gtk.Overlay? _overlayLayer;
		Gtk.GestureClick? _tapGesture;

		/// <inheritdoc/>
		public void Invalidate()
		{
			if (_graphicsView is null)
				return;

			_graphicsView.SetVisible(WindowElements.Count > 0);
			_graphicsView.QueueDraw();
		}

		/// <inheritdoc/>
		public virtual bool Initialize()
		{
			if (IsPlatformViewInitialized)
				return true;

			if (Window?.Handler is not WindowHandler handler || handler.PlatformView is null)
				return false;

			_overlayLayer = handler.OverlayLayer;

			_graphicsView = Gtk.DrawingArea.New();
			_graphicsView.SetHexpand(true);
			_graphicsView.SetVexpand(true);
			_graphicsView.SetCanTarget(DisableUITouchEventPassthrough);
			_graphicsView.SetDrawable(() => this);
			_overlayLayer.AddOverlay(_graphicsView);

			// Observe taps on the whole window in the capture phase so taps reach the overlay
			// even while the drawing area lets input pass through to the content below.
			_tapGesture = Gtk.GestureClick.New();
			_tapGesture.SetPropagationPhase(Gtk.PropagationPhase.Capture);
			_tapGesture.OnPressed += OnPressed;
			_overlayLayer.AddController(_tapGesture);

			IsPlatformViewInitialized = true;
			Invalidate();
			return IsPlatformViewInitialized;
		}

		/// <summary>
		/// Deinitializes the native event hooks and handlers used to drive the overlay.
		/// </summary>
		void DeinitializePlatformDependencies()
		{
			if (_tapGesture is not null)
			{
				_tapGesture.OnPressed -= OnPressed;
				_overlayLayer?.RemoveController(_tapGesture);
				_tapGesture = null;
			}

			if (_graphicsView is not null)
			{
				_overlayLayer?.RemoveOverlay(_graphicsView);
				_graphicsView = null;
			}

			_overlayLayer = null;
			IsPlatformViewInitialized = false;
		}

		void OnPressed(Gtk.GestureClick sender, Gtk.GestureClick.PressedSignalArgs args)
		{
			var point = new Point(args.X, args.Y);

			if (DisableUITouchEventPassthrough
				|| (EnableDrawableTouchHandling && _windowElements.Any(n => n.Contains(point))))
			{
				sender.SetState(Gtk.EventSequenceState.Claimed);
			}

			OnTappedInternal(point);
		}

		partial void OnDisableUITouchEventPassthroughSet() =>
			_graphicsView?.SetCanTarget(DisableUITouchEventPassthrough);
	}
}
