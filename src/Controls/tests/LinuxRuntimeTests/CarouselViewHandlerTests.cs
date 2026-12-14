using System.Collections.ObjectModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Handlers.Items;
using Microsoft.Maui.Hosting;
using Xunit;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class CarouselViewHandlerTests
{
	[GtkRuntimeFact]
	public void CollectionChanges_RebuildPagesAndKeepCurrentItem()
	{
		var items = new ObservableCollection<string> { "A", "B", "C" };
		var carousel = new CarouselView { ItemsSource = items, Position = 1 };

		WithHandler(carousel, stack =>
		{
			Assert.Equal("B", carousel.CurrentItem);
			Assert.Equal("page_1", stack.GetVisibleChildName());

			items.Insert(0, "Z");
			Assert.Equal(4, PageCount(stack));
			Assert.Equal(2, carousel.Position);
			Assert.Equal("B", carousel.CurrentItem);
			Assert.Equal("page_2", stack.GetVisibleChildName());

			items.Remove("B");
			Assert.Equal(3, PageCount(stack));
			Assert.Equal(2, carousel.Position);
			Assert.Equal("C", carousel.CurrentItem);

			carousel.Position = 0;
			Assert.Equal("Z", carousel.CurrentItem);
			Assert.Equal("page_0", stack.GetVisibleChildName());

			items.Clear();
			Assert.Equal(0, PageCount(stack));
			Assert.Null(carousel.CurrentItem);
		});
	}

	[GtkRuntimeFact]
	public void EmptyView_ShownUntilItemsAreAdded()
	{
		var items = new ObservableCollection<string>();
		var carousel = new CarouselView
		{
			ItemsSource = items,
			EmptyView = new Label { Text = "Nothing here" },
		};

		WithHandler(carousel, stack =>
		{
			Assert.Equal("empty", stack.GetVisibleChildName());
			Assert.Contains("Nothing here", LabelTexts(stack.GetVisibleChild()!));

			items.Add("First");
			Assert.Equal("page_0", stack.GetVisibleChildName());
			Assert.Equal("First", carousel.CurrentItem);

			items.Clear();
			Assert.Equal("empty", stack.GetVisibleChildName());
		});
	}

	static void WithHandler(CarouselView carousel, Action<Gtk.Stack> test)
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var handler = new CarouselViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		try
		{
			handler.SetVirtualView(carousel);
			test(Assert.IsAssignableFrom<Gtk.Stack>(handler.PlatformView.GetFirstChild()));
		}
		finally
		{
			((IElementHandler)handler).DisconnectHandler();
		}
	}

	static int PageCount(Gtk.Stack stack)
	{
		int count = 0;
		for (var child = stack.GetFirstChild(); child is not null; child = child.GetNextSibling())
			count++;
		return count;
	}

	static IEnumerable<string> LabelTexts(Gtk.Widget widget)
	{
		if (widget is Gtk.Label label)
			yield return label.GetText();
		for (var child = widget.GetFirstChild(); child is not null; child = child.GetNextSibling())
		{
			foreach (var text in LabelTexts(child))
				yield return text;
		}
	}
}
