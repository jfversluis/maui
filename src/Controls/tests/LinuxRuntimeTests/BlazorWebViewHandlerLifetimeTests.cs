using Microsoft.AspNetCore.Components.WebView.Maui;
using Microsoft.Maui.Hosting;
using MauiBlazorWebView = Microsoft.AspNetCore.Components.WebView.Maui.BlazorWebView;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class BlazorWebViewHandlerLifetimeTests
{
	[GtkRuntimeFact]
	public void DisconnectHandler_DisconnectsDetailedScriptMessageSignal_AndIsIdempotent()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var ownership = GtkTestMainLoop.OwnDefaultContext();
		var builder = MauiApp.CreateBuilder().UseMauiApp<Application>();
		builder.Services.AddMauiBlazorWebView();
		using var app = builder.Build();
		var view = new MauiBlazorWebView { HostPage = "wwwroot/index.html" };
		var handler = Assert.IsType<BlazorWebViewHandler>(view.ToHandler(new MauiContext(app.Services)));
		using var webView = Assert.IsType<WebKit.WebView>(handler.PlatformView);
		using var defaultContext = WebKit.WebContext.GetDefault();
		using var viewContext = webView.GetContext();
		Assert.NotEqual(
			defaultContext.Handle.DangerousGetHandle(),
			viewContext.Handle.DangerousGetHandle());
		using var manager = webView.GetUserContentManager();
		var signal = GObject.Functions.SignalLookup("script-message-received", WebKit.UserContentManager.GetGType());
		var detail = GLib.Functions.QuarkFromString("webwindowinterop");
		Assert.NotEqual(0u, signal);
		Assert.True(GObject.Functions.SignalHasHandlerPending(manager, signal, detail, true));

		((IElementHandler)handler).DisconnectHandler();
		Assert.False(GObject.Functions.SignalHasHandlerPending(manager, signal, detail, true));
		((IElementHandler)handler).DisconnectHandler();
		Assert.False(GObject.Functions.SignalHasHandlerPending(manager, signal, detail, true));
	}
}
