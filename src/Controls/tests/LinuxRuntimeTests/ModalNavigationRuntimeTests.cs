using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public sealed class ModalNavigationRuntimeTests
{
	[GtkRuntimeFact]
	public async Task ModalNavigation_PushesAndPopsModalLayer()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var context = new MauiContext(app.Services);
		var rootPage = new ContentPage { Content = new Label { Text = "root" } };
		var mauiWindow = new Window(rootPage);
		var gtkWindow = Gtk.Window.New();
		var windowContext = context.MakeWindowScope(gtkWindow, out var scope);
		var handler = mauiWindow.ToHandler(windowContext);
		Assert.Same(gtkWindow, handler.PlatformView);
		var container = ((WindowHandler)handler).RootContainer;
		Assert.Same(container, ((Gtk.Overlay)gtkWindow.GetChild()!).GetChild());
		var modal = new ContentPage { Content = new Label { Text = "modal" } };

		await rootPage.Navigation.PushModalAsync(modal, animated: false);
		Assert.Equal(1, container.ModalCount);
		Assert.NotNull(modal.Handler?.PlatformView);

		await rootPage.Navigation.PopModalAsync(animated: false);
		Assert.Equal(0, container.ModalCount);

		gtkWindow.SetChild(null);
		gtkWindow.Close();
		handler.DisconnectHandler();
		scope.Dispose();
	}
}
