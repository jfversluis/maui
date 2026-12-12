using Microsoft.AspNetCore.Components.WebView.Maui;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls.Handlers.Items;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Hosting;
using MauiBlazorWebView = Microsoft.AspNetCore.Components.WebView.Maui.BlazorWebView;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("MAUI app builder")]
public sealed class LinuxHandlerRegistrationTests
{
	[Theory]
	[InlineData(typeof(Button), typeof(ButtonHandler))]
	[InlineData(typeof(Entry), typeof(EntryHandler))]
	[InlineData(typeof(Label), typeof(LabelHandler))]
	[InlineData(typeof(ContentPage), typeof(PageHandler))]
	[InlineData(typeof(VerticalStackLayout), typeof(LayoutHandler))]
	[InlineData(typeof(Window), typeof(WindowHandler))]
	[InlineData(typeof(Border), typeof(BorderHandler))]
	[InlineData(typeof(Picker), typeof(PickerHandler))]
	[InlineData(typeof(CollectionView), typeof(CollectionViewHandler))]
	public void StandardBuilder_ResolvesLinuxHandlers(Type viewType, Type handlerType)
	{
		using var app = MauiApp.CreateBuilder()
			.UseMauiApp<Application>()
			.Build();

		var resolved = app.Services.GetRequiredService<IMauiHandlersFactory>().GetHandlerType(viewType);

		Assert.NotNull(resolved);
		Assert.True(handlerType.IsAssignableFrom(resolved), $"{viewType.Name} resolved {resolved}, expected {handlerType}.");
	}

	[Fact]
	public void AddMauiBlazorWebView_ResolvesLinuxBlazorWebViewHandler()
	{
		var builder = MauiApp.CreateBuilder()
			.UseMauiApp<Application>();
		builder.Services.AddMauiBlazorWebView();

		using var app = builder.Build();
		var handlers = app.Services.GetRequiredService<IMauiHandlersFactory>();

		// AddMauiBlazorWebView registers a factory, so resolve an instance rather than a type.
		Assert.IsType<BlazorWebViewHandler>(handlers.GetHandler(typeof(MauiBlazorWebView)));
	}
}
