using System;
using Microsoft.Maui.LifecycleEvents;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class WindowHandler : ElementHandler<IWindow, Gtk.Window>
	{
		WindowRootViewContainer? _rootContainer;
		Gtk.Overlay? _overlayLayer;
		AllocationObserver? _allocationObserver;

		internal WindowRootViewContainer RootContainer =>
			_rootContainer ??= WindowRootViewContainer.NewWithProperties([]);

		internal Gtk.Overlay OverlayLayer
		{
			get
			{
				if (_overlayLayer is null)
				{
					_overlayLayer = Gtk.Overlay.New();
					_overlayLayer.SetChild(RootContainer);
				}

				return _overlayLayer;
			}
		}

		protected override void ConnectHandler(Gtk.Window platformView)
		{
			base.ConnectHandler(platformView);

			platformView.SetChild(OverlayLayer);
			platformView.OnCloseRequest += OnCloseRequest;
			platformView.OnNotify += OnNotify;
			_allocationObserver = new AllocationObserver(RootContainer, OnAllocationChanged, null);
		}

		protected override void DisconnectHandler(Gtk.Window platformView)
		{
			platformView.OnCloseRequest -= OnCloseRequest;
			platformView.OnNotify -= OnNotify;
			_allocationObserver?.Dispose();
			_allocationObserver = null;

			base.DisconnectHandler(platformView);
		}

		bool OnCloseRequest(Gtk.Window sender, EventArgs args)
		{
			MauiContext?.Services.InvokeLifecycleEvents<LinuxLifecycle.OnWindowClosed>(del => del(sender));
			return false;
		}

		void OnNotify(GObject.Object sender, GObject.Object.NotifySignalArgs args)
		{
			if (args.Pspec.GetName() != "is-active")
				return;

			if (PlatformView.IsActive)
				VirtualView?.Activated();
			else
				VirtualView?.Deactivated();
		}

		void OnAllocationChanged(int width, int height)
		{
			if (width > 0 && height > 0)
				VirtualView?.FrameChanged(new Graphics.Rect(0, 0, width, height));
		}

		public static void MapTitle(IWindowHandler handler, IWindow window) =>
			handler.PlatformView.SetTitle(window.Title ?? string.Empty);

		public static void MapX(IWindowHandler handler, IWindow view)
		{
			// GTK 4 does not let clients position top-level windows.
		}

		public static void MapY(IWindowHandler handler, IWindow view)
		{
			// GTK 4 does not let clients position top-level windows.
		}

		public static void MapWidth(IWindowHandler handler, IWindow view) =>
			UpdateDefaultSize(handler, view);

		public static void MapHeight(IWindowHandler handler, IWindow view) =>
			UpdateDefaultSize(handler, view);

		public static void MapContent(IWindowHandler handler, IWindow window)
		{
			_ = handler.MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			if (handler is not WindowHandler windowHandler)
				return;

			var content = window.Content?.ToPlatform(handler.MauiContext);
			windowHandler.RootContainer.SetContent(content);
		}

		public static void MapToolbar(IWindowHandler handler, IWindow view)
		{
			if (view is IToolbarElement toolbarElement)
				ViewHandler.MapToolbar(handler, toolbarElement);
		}

		public static void MapMenuBar(IWindowHandler handler, IWindow view)
		{
			_ = handler.MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			if (view is not IMenuBarElement menuBarElement || handler is not WindowHandler windowHandler)
				return;

			var menuBar = menuBarElement.MenuBar?.ToHandler(handler.MauiContext).PlatformView as Gtk.Widget;
			windowHandler.RootContainer.SetMenuBar(menuBar);
		}

		public static void MapRequestDisplayDensity(IWindowHandler handler, IWindow window, object? args)
		{
			if (args is DisplayDensityRequest request)
				request.SetResult(handler.PlatformView.GetScaleFactor());
		}

		static void UpdateDefaultSize(IWindowHandler handler, IWindow window)
		{
			var width = double.IsNaN(window.Width) || window.Width <= 0 ? -1 : (int)window.Width;
			var height = double.IsNaN(window.Height) || window.Height <= 0 ? -1 : (int)window.Height;

			if (width > 0 || height > 0)
				handler.PlatformView.SetDefaultSize(width, height);
		}
	}
}
