using Microsoft.Extensions.Logging;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using Microsoft.Maui.Platforms.Linux.Gtk4.Platform;

namespace Microsoft.Maui.Platforms.Linux.Gtk4.Handlers;

public class WindowHandler : ElementHandler<IWindow, Gtk.Window>
{
	public static IPropertyMapper<IWindow, WindowHandler> Mapper =
		new PropertyMapper<IWindow, WindowHandler>(ElementHandler.ElementMapper)
		{
			[nameof(IWindow.Title)] = MapTitle,
			[nameof(IWindow.Content)] = MapContent,
			[nameof(IWindow.Width)] = MapWidth,
			[nameof(IWindow.Height)] = MapHeight,
			[nameof(IWindow.MinimumWidth)] = MapMinimumSize,
			[nameof(IWindow.MinimumHeight)] = MapMinimumSize,
			[nameof(IWindow.X)] = MapX,
			[nameof(IWindow.Y)] = MapY,
		};

	public static CommandMapper<IWindow, WindowHandler> CommandMapper = new(ElementCommandMapper)
	{
	};

	bool _destroying;
	GtkAllocationObserver? _allocationObserver;

	public WindowHandler() : base(Mapper, CommandMapper)
	{
	}

	public WindowHandler(IPropertyMapper? mapper) : base(mapper ?? Mapper, CommandMapper)
	{
	}

	protected override Gtk.Window CreatePlatformElement()
	{
		return MauiContext?.Services.GetService(typeof(Gtk.Window)) as Gtk.Window
			?? Gtk.Window.New();
	}

	public override void SetVirtualView(IElement view)
	{
		var changed = ((IElementHandler)this).VirtualView != view;
		base.SetVirtualView(view);
		if (changed)
			_allocationObserver?.Invalidate();
	}

	protected override void ConnectHandler(Gtk.Window platformView)
	{
		base.ConnectHandler(platformView);
		_destroying = false;

		if (platformView.GetChild() == null)
		{
			platformView.SetChild(WindowRootViewContainer.NewWithProperties([]));
		}

		platformView.OnCloseRequest += OnCloseRequest;
		platformView.OnNotify += OnWindowNotify;
		_allocationObserver = new GtkAllocationObserver(platformView.GetChild()!, (width, height) =>
		{
			if (!_destroying)
				VirtualView?.FrameChanged(new Rect(0, 0, width, height));
		}, MauiContext?.Services.GetService(typeof(ILogger<WindowHandler>)) as ILogger);

	}

	protected override void DisconnectHandler(Gtk.Window platformView)
	{
		_allocationObserver?.Dispose();
		_allocationObserver = null;

		platformView.OnCloseRequest -= OnCloseRequest;
		platformView.OnNotify -= OnWindowNotify;
		base.DisconnectHandler(platformView);
	}

	bool OnCloseRequest(Gtk.Window sender, EventArgs args)
	{
		if (VirtualView != null && !_destroying)
		{
			_destroying = true;
			GtkMauiApplication.Current.UnregisterWindow(VirtualView);
			VirtualView.Destroying();
		}
		return false; // allow GTK to destroy the window
	}

	void OnWindowNotify(GObject.Object sender, GObject.Object.NotifySignalArgs args)
	{
		if (VirtualView == null)
			return;
		var prop = args.Pspec.GetName();

		if (prop == "is-active")
		{
			if (PlatformView?.GetIsActive() == true)
				VirtualView.Activated();
			else
				VirtualView.Deactivated();
		}
	}


	public static void MapTitle(WindowHandler handler, IWindow window)
	{
		handler.PlatformView?.SetTitle(window.Title ?? string.Empty);
	}

	public static void MapContent(WindowHandler handler, IWindow window)
	{
		_ = handler.MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

		var child = handler.PlatformView?.GetChild();
		if (child is WindowRootViewContainer container && window.Content != null)
		{
			var platformContent = (Gtk.Widget)window.Content.ToPlatform(handler.MauiContext);
			container.AddPage(platformContent);
		}

		// Apply MenuBar from the content page
		if (handler.PlatformView != null && window.Content is Microsoft.Maui.Controls.Page page)
		{
			GtkMenuBarManager.ApplyToWindow(handler.PlatformView, page);
		}

	}

	public static void MapWidth(WindowHandler handler, IWindow window)
	{
		if (handler.PlatformView == null || !double.IsFinite(window.Width) || window.Width < 0)
			return;
		handler.PlatformView.GetDefaultSize(out _, out var h);
		handler.PlatformView.SetDefaultSize((int)window.Width, h > 0 ? h : 600);
	}

	public static void MapHeight(WindowHandler handler, IWindow window)
	{
		if (handler.PlatformView == null || !double.IsFinite(window.Height) || window.Height < 0)
			return;
		handler.PlatformView.GetDefaultSize(out var w, out _);
		handler.PlatformView.SetDefaultSize(w > 0 ? w : 800, (int)window.Height);
	}

	public static void MapX(WindowHandler handler, IWindow window)
	{
		// GTK4 on Wayland does not support setting window position.
		// On X11, this would require platform-specific code.
	}

	public static void MapMinimumSize(WindowHandler handler, IWindow window)
	{
		handler.PlatformView?.SetSizeRequest(
			ToMinimumRequest(window.MinimumWidth),
			ToMinimumRequest(window.MinimumHeight));
	}

	static int ToMinimumRequest(double value) =>
		double.IsFinite(value) && value >= 0
			? (int)Math.Min(int.MaxValue, Math.Ceiling(value))
			: -1;

	public static void MapY(WindowHandler handler, IWindow window)
	{
		// GTK4 on Wayland does not support setting window position.
		// On X11, this would require platform-specific code.
	}
}
