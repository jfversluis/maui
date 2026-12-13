using System.Diagnostics;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class RadioButtonTemplateLayoutTests
{
	[GtkRuntimeFact]
	public void TemplatedRadioButton_LaysOutItsTemplateAndHidesTheNativeIndicator()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var context = new MauiContext(app.Services);

		var templated = new RadioButton
		{
			Content = "Templated",
			ControlTemplate = new ControlTemplate(() => new Border
			{
				WidthRequest = 100,
				HeightRequest = 80,
				HorizontalOptions = LayoutOptions.Start,
				Content = new Grid { Children = { new ContentPresenter() } }
			})
		};
		var viewContent = new RadioButton { Content = new Label { Text = "View content" } };
		var stack = new VerticalStackLayout { Children = { templated, viewContent } };
		var host = new Grid { Children = { stack } };
		var native = (Gtk.Widget)host.ToPlatform(context);
		var templatedNative = (Gtk.CheckButton)templated.Handler!.PlatformView!;
		var viewContentNative = (Gtk.CheckButton)viewContent.Handler!.PlatformView!;
		var presented = (Label)((Grid)((Border)((IControlTemplated)templated).TemplateRoot!).Content!).Children.OfType<ContentPresenter>().Single().Content!;

		using var window = Gtk.Window.New();
		window.SetChild(native);
		window.SetDefaultSize(400, 300);
		window.Present();
		try
		{
			PumpUntil(() => templated.Height == 80 && presented.Handler?.PlatformView is Gtk.Widget label && label.GetAllocatedWidth() > 0);

			// The template defines the size, not the native check button.
			var templateRoot = (Border)((IControlTemplated)templated).TemplateRoot!;
			Assert.Equal(80, templated.Height);
			Assert.Equal(new Rect(0, 0, 100, 80), templateRoot.Frame);
			Assert.Equal(100, ((Gtk.Widget)templateRoot.Handler!.PlatformView!).GetAllocatedWidth());
			var labelWidget = (Gtk.Widget)presented.Handler!.PlatformView!;
			Assert.True(labelWidget.GetAllocatedHeight() > 0, "The template content was not allocated.");
			Assert.True(labelWidget.IsAncestor(templatedNative));

			// The template draws its own check state.
			Assert.False(Indicator(templatedNative).GetVisible());

			// Without a template, View content falls back to its string representation.
			Assert.True(Indicator(viewContentNative).GetVisible());
			Assert.Equal(viewContent.Content.ToString(), viewContentNative.GetLabel());
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			foreach (var view in new View[] { host, stack, templated, viewContent })
				view.Handler?.DisconnectHandler();
		}
	}

	[GtkRuntimeFact]
	public void RadioButtonBorder_OutlinesTheWholeControlUnlessTemplated()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var context = new MauiContext(app.Services);

		var plain = new RadioButton { Content = "Plain", HorizontalOptions = LayoutOptions.Start };
		var bordered = new RadioButton { Content = "Plain", HorizontalOptions = LayoutOptions.Start, BorderColor = Colors.Red, BorderWidth = 4, CornerRadius = 12 };
		var templated = new RadioButton
		{
			Content = "Templated",
			BorderColor = Colors.Red,
			BorderWidth = 4,
			ControlTemplate = new ControlTemplate(() => new Border { Content = new ContentPresenter() })
		};
		var stack = new VerticalStackLayout { Children = { plain, bordered, templated } };
		var native = (Gtk.Widget)stack.ToPlatform(context);
		var plainNative = (Gtk.CheckButton)plain.Handler!.PlatformView!;
		var borderedNative = (Gtk.CheckButton)bordered.Handler!.PlatformView!;
		var templatedNative = (Gtk.CheckButton)templated.Handler!.PlatformView!;

		using var window = Gtk.Window.New();
		window.SetChild(native);
		window.SetDefaultSize(400, 300);
		window.Present();
		try
		{
			PumpUntil(() => plainNative.GetAllocatedWidth() > 0 && borderedNative.GetAllocatedWidth() > 0);

			// Like the other platforms, the border surrounds the control, not the indicator.
			Assert.Equal(Indicator(plainNative).GetAllocatedWidth(), Indicator(borderedNative).GetAllocatedWidth());
			Assert.Equal(plainNative.GetAllocatedWidth() + 8, borderedNative.GetAllocatedWidth());
			Assert.Equal(plainNative.GetAllocatedHeight() + 8, borderedNative.GetAllocatedHeight());

			// A control template draws its own border.
			Assert.DoesNotContain("border", templatedNative.GetCss(), StringComparison.Ordinal);
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
			foreach (var view in new View[] { stack, plain, bordered, templated })
				view.Handler?.DisconnectHandler();
		}
	}

	static Gtk.Widget Indicator(Gtk.CheckButton button)
	{
		for (var child = button.GetFirstChild(); child is not null; child = child.GetNextSibling())
		{
			if (child.GetCssName() == "radio")
				return child;
		}

		throw new InvalidOperationException("The check button has no radio indicator.");
	}

	static void PumpUntil(Func<bool> condition)
	{
		var timer = Stopwatch.StartNew();
		while (!condition() && timer.Elapsed < TimeSpan.FromSeconds(5))
		{
			GtkTestMainLoop.Iterate();
			Thread.Sleep(1);
		}
	}
}
