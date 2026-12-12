using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platforms.Linux.Gtk4.Sample.Pages;

public class HomePage : ContentPage
{
	public HomePage()
	{
		Title = "Home";
		Content = new ScrollView
		{
			Content = new VerticalStackLayout
			{
				Spacing = 16,
				Padding = new Thickness(24),
				Children =
				{
					new Label
					{
						Text = "🐧 .NET MAUI on Linux",
						FontSize = 32,
						HorizontalTextAlignment = TextAlignment.Center,
						FontAttributes = FontAttributes.Bold,
					},
					new Label
					{
						Text = "Rendered natively with GTK4 via GirCore",
						FontSize = 16,
						HorizontalTextAlignment = TextAlignment.Center,
						TextColor = Colors.Gray,
					},
					new BoxView { HeightRequest = 2, Color = Colors.DodgerBlue },

					new Label
					{
						Text = "This sample app demonstrates the Microsoft.Maui.Platforms.Linux.Gtk4 backend — " +
							"an in-tree .NET MAUI backend that maps shared controls " +
							"to native GTK4 widgets.",
						FontSize = 14,
					},

					new Border
					{
						Stroke = Colors.DodgerBlue,
						StrokeThickness = 1,
						Padding = new Thickness(16),
						Content = new VerticalStackLayout
						{
							Spacing = 8,
							Children =
							{
								new Label { Text = "Platform Details", FontSize = 18, FontAttributes = FontAttributes.Bold },
								new Label { Text = "• Native GTK4 control handlers", FontSize = 14 },
								new Label { Text = "• GTK4 widgets via GirCore.Gtk-4.0 (v0.8.1)", FontSize = 14 },
								new Label { Text = "• WebKitGTK 6.0 for BlazorWebView", FontSize = 14 },
								new Label { Text = "• Cairo-backed ICanvas for GraphicsView", FontSize = 14 },
								new Label { Text = $"• MAUI: {typeof(Application).Assembly.GetName().Version}", FontSize = 14 },
								new Label { Text = $"• Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}", FontSize = 14, TextColor = Colors.Gray },
								new Label { Text = $"• OS: {System.Runtime.InteropServices.RuntimeInformation.OSDescription}", FontSize = 14, TextColor = Colors.Gray },
							}
						}
					},

					new Label
					{
						Text = "Use the menu on the left to explore different control demos.",
						FontSize = 14,
						TextColor = Colors.Gray,
						HorizontalTextAlignment = TextAlignment.Center,
					},
				}
			}
		};
	}
}
