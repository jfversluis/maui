using System.Runtime.CompilerServices;
using Microsoft.Maui.Platform;
using PlatformView = Gtk.Widget;

namespace Microsoft.Maui.Handlers
{
	public partial class ViewHandler
	{
		static readonly ConditionalWeakTable<PlatformView, Gtk.EventControllerFocus> s_focusControllers = new();

		partial void ConnectingHandler(PlatformView? platformView)
		{
			if (platformView is null || s_focusControllers.TryGetValue(platformView, out _))
				return;

			var controller = Gtk.EventControllerFocus.New();
			controller.OnEnter += OnFocusEnter;
			controller.OnLeave += OnFocusLeave;
			platformView.AddController(controller);
			s_focusControllers.Add(platformView, controller);
		}

		partial void DisconnectingHandler(PlatformView platformView)
		{
			if (s_focusControllers.TryGetValue(platformView, out var controller))
			{
				controller.OnEnter -= OnFocusEnter;
				controller.OnLeave -= OnFocusLeave;
				platformView.RemoveController(controller);
				s_focusControllers.Remove(platformView);
			}
			UpdateIsFocused(false);
		}

		void OnFocusEnter(Gtk.EventControllerFocus sender, System.EventArgs args) => UpdateIsFocused(true);

		void OnFocusLeave(Gtk.EventControllerFocus sender, System.EventArgs args) => UpdateIsFocused(false);

		void UpdateIsFocused(bool isFocused)
		{
			if (VirtualView is { } virtualView && virtualView.IsFocused != isFocused)
				virtualView.IsFocused = isFocused;
		}

		static partial void MappingFrame(IViewHandler handler, IView view)
		{
			// The clip geometry depends on the arranged size.
			handler.ToPlatform().UpdateClip(view);
		}

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.TranslationX"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapTranslationX(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.TranslationY"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapTranslationY(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.Scale"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapScale(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.ScaleX"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapScaleX(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.ScaleY"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapScaleY(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.Rotation"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapRotation(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.RotationX"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapRotationX(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.RotationY"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapRotationY(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.AnchorX"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapAnchorX(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps a view's abstract <see cref="ITransform.AnchorY"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapAnchorY(IViewHandler handler, IView view) =>
			handler.ToPlatform().UpdateTransformation(view);

		/// <summary>
		/// Maps the abstract <see cref="IView"/> to the platform-specific implementations of a <see cref="IContextFlyoutElement"/>.
		/// </summary>
		/// <remarks> If the <paramref name="view"/> can't be cast to a <see cref="IContextFlyoutElement"/>, this method does nothing.</remarks>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapContextFlyout(IViewHandler handler, IView view)
		{
			if (view is not IContextFlyoutElement contextFlyoutElement || handler.MauiContext is null)
				return;

			if (handler.IsConnectingHandler() && contextFlyoutElement.ContextFlyout is null)
				return;

			if (handler.ToPlatform() is Gtk.Widget widget)
				ContextFlyoutController.Update(widget, contextFlyoutElement.ContextFlyout, handler.MauiContext);
		}

		/// <summary>
		/// Maps the <see cref="IToolbarElement.Toolbar"/> of a view to the window's toolbar area.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="view">The associated <see cref="IView"/> instance.</param>
		public static void MapToolbar(IViewHandler handler, IView view)
		{
			if (view is IToolbarElement toolbarElement)
				MapToolbar(handler, toolbarElement);
		}

		internal static void MapToolbar(IElementHandler handler, IToolbarElement toolbarElement)
		{
			if (handler.MauiContext is null || toolbarElement.Toolbar is null)
				return;

			if (handler.MauiContext.GetOptionalPlatformWindow()?.GetRootContainer() is not WindowRootViewContainer root)
				return;

			if (toolbarElement.Toolbar.ToHandler(handler.MauiContext).PlatformView is Gtk.Widget toolbar)
				root.SetToolbar(toolbar, handler.PlatformView as Gtk.Widget);
		}
	}
}
