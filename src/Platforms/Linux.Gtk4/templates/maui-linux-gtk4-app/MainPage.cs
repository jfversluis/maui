using Microsoft.Maui.Controls;
#if (blazor)
using Microsoft.AspNetCore.Components.WebView.Maui;
#endif

namespace MauiLinuxApp;

public class MainPage : ContentPage
{
#if (!blazor)
	int _count;
#endif

	public MainPage()
	{
#if (blazor)
		var webView = new BlazorWebView { HostPage = "wwwroot/index.html" };
		webView.RootComponents.Add(new RootComponent
		{
			Selector = "#app",
			ComponentType = typeof(Components.Counter),
		});
		Content = webView;
#else
		var label = new Label
		{
			Text = "Hello, MAUI on Linux!",
			FontSize = 32,
			HorizontalOptions = LayoutOptions.Center,
		};

		var countLabel = new Label
		{
			Text = "Click count: 0",
			FontSize = 18,
			HorizontalOptions = LayoutOptions.Center,
		};

		var button = new Button
		{
			Text = "Click me",
			HorizontalOptions = LayoutOptions.Center,
		};

		button.Clicked += (s, e) =>
		{
			_count++;
			countLabel.Text = $"Click count: {_count}";
		};

		Content = new VerticalStackLayout
		{
			Spacing = 25,
			Padding = 30,
			VerticalOptions = LayoutOptions.Center,
			Children = { label, button, countLabel },
		};
#endif
	}
}
