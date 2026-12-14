using System.Diagnostics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;
using Xunit;
using static Microsoft.Maui.Controls.LinuxRuntimeTests.GtkSignalAssertions;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class CollectionViewHandlerTests(ITestOutputHelper output)
{
	[GtkRuntimeFact]
	public void SemanticHint_UsesHelpTextOnlyWhenGtkSupportsIt()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var collection = new CollectionView { ItemsSource = new[] { "One" } };
		SemanticProperties.SetDescription(collection, "Items");
		SemanticProperties.SetHint(collection, "Pick one");
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		try
		{
			handler.SetVirtualView(collection);
			var widget = handler.PlatformView;

			if (GtkRuntime.SupportsAccessibleHelpText)
			{
				Assert.Equal("Items", widget.GetAccessibleText(Gtk.AccessibleProperty.Description));
				Assert.Equal("Pick one", widget.GetAccessibleText(Gtk.AccessibleProperty.HelpText));
			}
			else
			{
				Assert.Equal("Items — Pick one", widget.GetAccessibleText(Gtk.AccessibleProperty.Description));
				Assert.Null(widget.GetAccessibleText(Gtk.AccessibleProperty.HelpText));
			}
		}
		finally
		{
			((IElementHandler)handler).DisconnectHandler();
		}
	}

	[GtkRuntimeFact]
	public void ScrollTo_GroupIndexTargetsItemInRequestedGroup()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var collection = new CollectionView
		{
			IsGrouped = true,
			ItemsSource = new[]
			{
				Enumerable.Range(0, 20).Select(index => $"First group item {index}").ToArray(),
				Enumerable.Range(0, 20).Select(index => $"Second group item {index}").ToArray(),
			},
		};
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(collection);
			window.SetDefaultSize(400, 160);
			window.SetChild(handler.PlatformView);
			window.Present();
			WaitUntil(() => handler.PlatformView.GetAllocatedHeight() > 0);

			collection.ScrollTo(0, 1, ScrollToPosition.Start, animate: false);
			WaitUntil(() => ((Gtk.ScrolledWindow)handler.PlatformView).GetVadjustment().GetValue() > 0);
			Assert.True(((Gtk.ScrolledWindow)handler.PlatformView).GetVadjustment().GetValue() > 0);
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}
	}

	[GtkRuntimeFact]
	public void EmptyViewHeight_AccountsForStringHeaderAndUnrealizedFooter()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var collection = new CollectionView
		{
			Header = "Header",
			Footer = "Footer",
			EmptyView = new Label { Text = "No items", VerticalOptions = LayoutOptions.Center },
			ItemsSource = Array.Empty<string>(),
		};
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(collection);
			window.SetDefaultSize(400, 300);
			window.SetChild(handler.PlatformView);
			window.Present();
			Gtk.Widget? emptyRow = null;
			WaitUntil(() =>
			{
				emptyRow = FindWidgetWithCssClass(handler.PlatformView, "maui-collectionview-empty-row");
				return emptyRow?.GetAllocatedHeight() > 0;
			});

			emptyRow!.GetSizeRequest(out _, out var requestedHeight);
			Assert.True(requestedHeight < handler.PlatformView.GetAllocatedHeight(),
				$"Expected header/footer height to be excluded from empty row; request={requestedHeight}, viewport={handler.PlatformView.GetAllocatedHeight()}.");
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}
	}

	[GtkRuntimeFact]
	public void EmptyViewHeight_AccountsForHeaderAndFooterViews()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var header = new Label { Text = "Header view", HeightRequest = 60 };
		var footer = new Label { Text = "Footer view", HeightRequest = 80 };
		var collection = new CollectionView
		{
			Header = header,
			Footer = footer,
			EmptyView = "No items",
			ItemsSource = Array.Empty<string>(),
		};
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(collection);
			window.SetDefaultSize(400, 300);
			window.SetChild(handler.PlatformView);
			window.Present();

			var requestedHeight = -1;
			var headerHeight = 0;
			var footerHeight = 0;
			WaitUntil(() =>
			{
				FindWidgetWithCssClass(handler.PlatformView, "maui-collectionview-empty-row")?.GetSizeRequest(out _, out requestedHeight);
				headerHeight = (header.Handler?.PlatformView as Gtk.Widget)?.GetAllocatedHeight() ?? 0;
				footerHeight = (footer.Handler?.PlatformView as Gtk.Widget)?.GetAllocatedHeight() ?? 0;
				return headerHeight >= 60 && footerHeight >= 80 &&
					requestedHeight == handler.PlatformView.GetAllocatedHeight() - headerHeight - footerHeight;
			}, () => $"Expected the empty row to fill the viewport between the header and footer views; request={requestedHeight}, header={headerHeight}, footer={footerHeight}, viewport={handler.PlatformView.GetAllocatedHeight()}.");
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}
	}

	[GtkRuntimeFact]
	public void RootViewMargins_OffsetHeaderAndEmptyViewInTheirRows()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var header = new Label { Text = "Header view", Margin = new Thickness(10, 25, 30, 5) };
		var empty = new Label { Text = "No items", Margin = new Thickness(10, 25, 30, 5), VerticalOptions = LayoutOptions.Start };
		var collection = new CollectionView
		{
			Header = header,
			EmptyView = empty,
			ItemsSource = Array.Empty<string>(),
		};
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(collection);
			window.SetDefaultSize(400, 300);
			window.SetChild(handler.PlatformView);
			window.Present();
			WaitUntil(() => IsInset(header) && IsInset(empty),
				() => $"Expected margins to inset the root views; header {Describe(header)}, empty view {Describe(empty)}.");
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}

		static bool IsInset(View view)
		{
			if (view.Handler?.PlatformView is not Gtk.Widget widget || widget.GetParent() is not { } parent
				|| !widget.ComputeBounds(parent, out var bounds))
			{
				return false;
			}

			return Math.Abs(bounds.GetX() - 10) < 0.5 && Math.Abs(bounds.GetY() - 25) < 0.5
				&& parent.GetWidth() > 40
				&& Math.Abs(bounds.GetWidth() - (parent.GetWidth() - 40)) < 0.5
				&& Math.Abs(bounds.GetWidth() - view.Frame.Width) < 0.5;
		}

		static string Describe(View view)
		{
			if (view.Handler?.PlatformView is not Gtk.Widget widget || widget.GetParent() is not { } parent
				|| !widget.ComputeBounds(parent, out var bounds))
			{
				return "not realized";
			}

			return $"at {bounds.GetX()},{bounds.GetY()} {bounds.GetWidth()}x{bounds.GetHeight()} in {parent.GetWidth()}, frame {view.Frame}";
		}
	}

	[GtkRuntimeFact]
	public void EmptyViewTemplateSelector_IsNotAskedToSelectForNullEmptyView()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var selector = new RecordingSelector();
		var collection = new CollectionView
		{
			EmptyViewTemplate = selector,
			ItemsSource = Array.Empty<string>(),
		};
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(collection);
			window.SetDefaultSize(400, 300);
			window.SetChild(handler.PlatformView);
			window.Present();
			WaitUntil(() => handler.PlatformView.GetAllocatedHeight() > 0);
			while (GLib.MainContext.Default().Pending())
				GLib.MainContext.Default().Iteration(false);
			Assert.DoesNotContain(null, selector.Items);

			collection.EmptyView = "Xamarin";
			WaitUntil(() => selector.Label?.Handler?.PlatformView is Gtk.Widget widget && widget.GetParent() != null,
				() => $"Expected the selected EmptyView template to be shown; selector items: {string.Join(", ", selector.Items)}.");
			Assert.Equal(["Xamarin"], selector.Items);
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}
	}

	sealed class RecordingSelector : DataTemplateSelector
	{
		public List<object?> Items { get; } = [];

		public Label? Label { get; set; }

		protected override DataTemplate OnSelectTemplate(object item, BindableObject container)
		{
			Items.Add(item);
			return new DataTemplate(() => Label = new Label { Text = "No items to display." });
		}
	}

	[GtkRuntimeFact]
	public void HeaderAndFooterViews_ReusedWhenGtkRebindsRows()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var header = new Label { Text = "Header view" };
		var footer = new Label { Text = "Footer view" };
		var collection = new CollectionView
		{
			Header = header,
			Footer = footer,
			// More rows than GTK keeps bound around the anchor (about 200), so the ends get unbound.
			ItemsSource = Enumerable.Range(0, 1000).Select(index => $"Item {index}").ToArray(),
		};
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(collection);
			window.SetDefaultSize(400, 160);
			window.SetChild(handler.PlatformView);
			window.Present();
			WaitUntil(() => IsShown(header));
			var headerHandler = header.Handler!;
			var headerWidget = (Gtk.Widget)headerHandler.PlatformView!;
			// GTK keeps the focused row bound, so move focus along with the scroll position.
			var listView = (Gtk.ListView)((Gtk.ScrolledWindow)handler.PlatformView).GetChild()!;
			const uint footerRow = 1001;

			WaitUntil(() =>
			{
				listView.ScrollTo(footerRow, Gtk.ListScrollFlags.Focus, null);
				return IsShown(footer) && headerWidget.GetParent() == null;
			}, () => $"Expected GTK to unbind the header row at the end of the list; header parent={headerWidget.GetParent() != null}, footer shown={IsShown(footer)}.");
			var footerHandler = footer.Handler!;
			var footerWidget = (Gtk.Widget)footerHandler.PlatformView!;

			WaitUntil(() =>
			{
				listView.ScrollTo(0, Gtk.ListScrollFlags.Focus, null);
				return IsShown(header);
			}, () => "Expected GTK to rebind the header row after scrolling back to the top.");
			WaitUntil(() =>
			{
				listView.ScrollTo(footerRow, Gtk.ListScrollFlags.Focus, null);
				return IsShown(footer);
			});

			Assert.Same(headerHandler, header.Handler);
			Assert.Same(headerWidget, header.Handler!.PlatformView);
			Assert.Same(footerHandler, footer.Handler);
			Assert.Same(footerWidget, footer.Handler!.PlatformView);
			Assert.Same(collection, header.Parent);
			Assert.Same(collection, footer.Parent);
			var children = ((IVisualTreeElement)collection).GetVisualChildren();
			Assert.Single(children, child => ReferenceEquals(child, header));
			Assert.Single(children, child => ReferenceEquals(child, footer));
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}

		static bool IsShown(View view) =>
			view.Handler?.PlatformView is Gtk.Widget widget && widget.GetParent() != null && widget.GetAllocatedHeight() > 0;
	}

	[GtkRuntimeFact]
	public void SingleSelection_DoesNotSelectARowImplicitly()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var collection = new CollectionView
		{
			SelectionMode = SelectionMode.Single,
			Header = "Header",
			ItemsSource = new[] { "One", "Two", "Three" },
		};
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(collection);
			window.SetChild(handler.PlatformView);
			window.Present();
			WaitUntil(() => NativeLabelTexts(handler.PlatformView).Contains("Three"));
			AssertSelectedRows(rowCount: 4);

			collection.ItemsSource = new[] { "Four", "Five" };
			WaitUntil(() => NativeLabelTexts(handler.PlatformView).Contains("Five"));
			AssertSelectedRows(rowCount: 3);

			collection.SelectedItem = "Five";
			AssertSelectedRows(rowCount: 3, 2);
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}

		// Rows are the Header row followed by the items.
		void AssertSelectedRows(int rowCount, params uint[] expected)
		{
			var model = ((Gtk.ListView)((Gtk.ScrolledWindow)handler.PlatformView).GetChild()!).GetModel()!;
			var selected = Enumerable.Range(0, rowCount).Select(index => (uint)index).Where(model.IsSelected).ToArray();
			Assert.Equal(expected, selected);
			if (expected.Length == 0)
			{
				Assert.Null(collection.SelectedItem);
				Assert.Empty(collection.SelectedItems);
			}
		}
	}

	static Gtk.Widget? FindWidgetWithCssClass(Gtk.Widget widget, string cssClass)
	{
		if (widget.HasCssClass(cssClass))
			return widget;
		for (var child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
			if (FindWidgetWithCssClass(child, cssClass) is { } match)
				return match;
		return null;
	}

	[GtkRuntimeFact]
	public void Accessibility_ExclusionWinsOverHeading_AndRestoresCurrentRole()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var collection = new CollectionView { ItemsSource = new[] { "Item" } };
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		handler.SetVirtualView(collection);
		try
		{
			var widgets = new[] { (Gtk.Widget)handler.PlatformView, ((Gtk.ScrolledWindow)handler.PlatformView).GetChild()! };
			void AssertRoles(Gtk.AccessibleRole expected)
			{
				CollectionViewController.MapAccessibility(handler.Controller, collection);
				handler.UpdateValue(nameof(IView.Semantics));
				Assert.All(widgets, widget => Assert.Equal(expected, widget.AccessibleRole));
			}

			SemanticProperties.SetHeadingLevel(collection, SemanticHeadingLevel.Level1);
			AssertRoles(Gtk.AccessibleRole.Heading);
			AutomationProperties.SetExcludedWithChildren(collection, true);
			AssertRoles(Gtk.AccessibleRole.None);
			SemanticProperties.SetHeadingLevel(collection, SemanticHeadingLevel.None);
			AssertRoles(Gtk.AccessibleRole.None);
			AutomationProperties.SetExcludedWithChildren(collection, false);
			AssertRoles(Gtk.AccessibleRole.List);
			AutomationProperties.SetIsInAccessibleTree(collection, false);
			SemanticProperties.SetHeadingLevel(collection, SemanticHeadingLevel.Level2);
			AssertRoles(Gtk.AccessibleRole.None);
			AutomationProperties.SetIsInAccessibleTree(collection, true);
			AssertRoles(Gtk.AccessibleRole.Heading);
			SemanticProperties.SetHeadingLevel(collection, SemanticHeadingLevel.None);
			AssertRoles(Gtk.AccessibleRole.List);
		}
		finally
		{
			((IElementHandler)handler).DisconnectHandler();
		}
	}

	[GtkRuntimeFact]
	public void NativeFactory_ParentsRealizedItems_AndCleansUpOnReloadRebuildAndDisconnect()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>()
			.ConfigureMauiHandlers(handlers => handlers.AddHandler<Label, DisconnectTrackingLabelHandler>())
			.Build();
		var created = new List<Label>();
		var connected = new List<DisconnectTrackingLabelHandler>();
		void Track(Label label, bool isRoot = true)
		{
			if (isRoot)
				created.Add(label);
			label.HandlerChanged += (_, _) =>
			{
				if (label.Handler is DisconnectTrackingLabelHandler tracking && !connected.Contains(tracking))
					connected.Add(tracking);
			};
		}
		var collection = new CollectionView
		{
			ItemsSource = new[] { "Card title", "Card title" },
			ItemTemplate = new DataTemplate(() =>
			{
				var label = new Label { AutomationId = "Card" };
				label.SetBinding(Label.TextProperty, ".");
				Track(label);
				return label;
			}),
		};
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(collection);
			window.SetDefaultSize(400, 300);
			window.SetChild(handler.PlatformView);
			window.Present();
			WaitUntil(() => created.Count >= 2);

			var realized = created.Where(view => view.Handler != null).ToArray();
			var originalHandlers = connected.ToArray();
			Assert.Equal(2, realized.Length);
			Assert.Equal(2, originalHandlers.Length);
			Assert.All(originalHandlers, item => Assert.Equal(0, item.DisconnectCount));
			Assert.All(realized, view => Assert.Same(collection, view.Parent));
			Assert.Equal(2, ((IVisualTreeElement)collection).GetVisualChildren().Count);
			var tree = ((IVisualTreeElement)collection).GetVisualChildren().OfType<Label>();
			Assert.Equal(2, tree.Count(child => child.Text == "Card title" && child.AutomationId == "Card"));

			collection.ItemsSource = new[] { "Replacement" };
			WaitUntil(() => created.Any(view => view.Text == "Replacement") && realized.All(view => view.Parent == null));
			Assert.All(realized, view => Assert.Null(view.Parent));
			Assert.All(originalHandlers, item => Assert.Equal(1, item.DisconnectCount));
			Assert.Single(((IVisualTreeElement)collection).GetVisualChildren());

			var beforeRebuild = created.ToArray();
			var beforeRebuildHandlers = connected.ToArray();
			collection.ItemTemplate = new DataTemplate(() =>
			{
				var label = new Label { Text = "New template" };
				Track(label);
				return label;
			});
			WaitUntil(() => created.Any(view => view.Text == "New template" && view.Handler != null));
			Assert.All(beforeRebuild, view => Assert.Null(view.Parent));
			Assert.All(beforeRebuildHandlers, item => Assert.Equal(1, item.DisconnectCount));
			Assert.Single(((IVisualTreeElement)collection).GetVisualChildren());

			collection.GroupHeaderTemplate = new DataTemplate(() =>
			{
				var label = new Label { Text = "Group header" };
				Track(label);
				return label;
			});
			collection.IsGrouped = true;
			collection.ItemsSource = new[] { new[] { "Grouped card" } };
			WaitUntil(() => created.Any(view => view.Text == "Group header" && view.Handler != null));
			Assert.Contains(((IVisualTreeElement)collection).GetVisualChildren(),
				view => view is Label { Text: "Group header", Parent: not null });
			Assert.Equal(2, ((IVisualTreeElement)collection).GetVisualChildren().Count);

			var previousHeader = Assert.Single(created, view => view.Text == "Group header" && view.Parent != null);
			collection.GroupHeaderTemplate = new DataTemplate(() =>
			{
				var label = new Label { Text = "Replacement group header" };
				Track(label);
				return label;
			});
			WaitUntil(() => previousHeader.Parent == null &&
				created.Any(view => view.Text == "Replacement group header" && view.Parent == collection));
			var updatedTree = ((IVisualTreeElement)collection).GetVisualChildren().OfType<Label>();
			Assert.Contains(updatedTree, child => child.Text == "Replacement group header");
			Assert.DoesNotContain(updatedTree, child => child.Text == "Group header");
			Assert.Equal(2, ((IVisualTreeElement)collection).GetVisualChildren().Count);

			collection.ItemTemplate = null;
			WaitUntil(() => ((IVisualTreeElement)collection).GetVisualChildren().Count == 1 &&
				NativeLabelTexts(handler.PlatformView).Contains("Grouped card"));
			var headerWithoutItemTemplate = Assert.IsType<Label>(
				Assert.Single(((IVisualTreeElement)collection).GetVisualChildren()));
			Assert.Equal("Replacement group header", headerWithoutItemTemplate.Text);
			collection.GroupHeaderTemplate = new DataTemplate(() =>
			{
				var label = new Label { Text = "Header with default rows" };
				Track(label);
				return label;
			});
			WaitUntil(() => headerWithoutItemTemplate.Parent == null &&
				created.Any(view => view.Text == "Header with default rows" && view.Parent == collection));
			var defaultRowsTree = ((IVisualTreeElement)collection).GetVisualChildren().OfType<Label>();
			Assert.Contains(defaultRowsTree, child => child.Text == "Header with default rows");
			Assert.Contains("Grouped card", NativeLabelTexts(handler.PlatformView));

			collection.GroupHeaderTemplate = null;
			WaitUntil(() => created.All(view => view.Parent == null) &&
				NativeLabelTexts(handler.PlatformView).Contains("Grouped card"));
			Assert.Empty(((IVisualTreeElement)collection).GetVisualChildren());
			Assert.All(connected, item => Assert.Equal(1, item.DisconnectCount));

			collection.GroupHeaderTemplate = new DataTemplate(() =>
			{
				var label = new Label { Text = "Disconnect header" };
				Track(label);
				return label;
			});
			var nestedRoots = new List<VerticalStackLayout>();
			var nestedLeaves = new List<Label>();
			View CreateNestedItem()
			{
				var label = new Label { Text = "Disconnect item" };
				Track(label, isRoot: false);
				nestedLeaves.Add(label);
				var root = new VerticalStackLayout { new ContentView { Content = label } };
				nestedRoots.Add(root);
				return root;
			}
			collection.ItemTemplate = new DataTemplate(CreateNestedItem);
			WaitUntil(() => nestedRoots.Any(view => view.Parent == collection) &&
				nestedLeaves.Any(view => view.Handler != null));
			var firstNestedRoot = Assert.Single(nestedRoots, view => view.Parent == collection);
			var firstNestedLeaf = Assert.IsType<Label>(
				Assert.IsType<ContentView>(Assert.Single(firstNestedRoot.Children)).Content);
			var firstNestedHandler = Assert.IsType<DisconnectTrackingLabelHandler>(firstNestedLeaf.Handler);
			Assert.Equal(0, firstNestedHandler.DisconnectCount);
			collection.ItemsSource = new[] { new[] { "Replacement nested card" } };
			WaitUntil(() => firstNestedRoot.Parent == null &&
				nestedRoots.Any(view => view.Parent == collection));
			Assert.Equal(1, firstNestedHandler.DisconnectCount);

			var beforeNestedRebuild = connected.ToArray();
			var oldNestedRoots = nestedRoots.ToArray();
			collection.ItemTemplate = new DataTemplate(CreateNestedItem);
			WaitUntil(() => oldNestedRoots.All(view => view.Parent == null) &&
				nestedRoots.Any(view => view.Parent == collection));
			Assert.All(beforeNestedRebuild, item => Assert.Equal(1, item.DisconnectCount));
			Assert.Equal(2, ((IVisualTreeElement)collection).GetVisualChildren().Count);
			Assert.Contains(connected, item => item.DisconnectCount == 0);
			((IElementHandler)handler).DisconnectHandler();
			Assert.All(created, view => Assert.Null(view.Parent));
			Assert.All(nestedRoots, view => Assert.Null(view.Parent));
			Assert.All(connected, item => Assert.Equal(1, item.DisconnectCount));
			Assert.Empty(((IVisualTreeElement)collection).GetVisualChildren());
			((IElementHandler)handler).DisconnectHandler();
			Assert.All(connected, item => Assert.Equal(1, item.DisconnectCount));

			VerifyOwnedSignalLifetime(app.Services);
			VerifyLayoutCallbackLifetime(app.Services, window);
			VerifyGroupedHeaderRefresh(app.Services, window, singlePass: false);
			VerifyGroupedHeaderRefresh(app.Services, window, singlePass: true);
			VerifyTemplateRefreshState(app.Services, window);
		}
		finally
		{
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}
	}

	static void VerifyOwnedSignalLifetime(IServiceProvider services)
	{
		var collection = new CollectionView { ItemsSource = new[] { "First", "Second" } };
		var handler = new CollectionViewHandler();
		var layout = new Grid();
		var layoutHandler = new LayoutHandler();
		handler.SetMauiContext(new MauiContext(services));
		layoutHandler.SetMauiContext(new MauiContext(services));
		try
		{
			handler.SetVirtualView(collection);
			var listView = Assert.IsType<Gtk.ListView>(((Gtk.ScrolledWindow)handler.PlatformView).GetChild());
			var factory = Assert.IsType<Gtk.SignalListItemFactory>(listView.GetFactory());
			AssertFactorySignals(factory, setup: true, bind: true, unbind: false, teardown: false);

			var retiredFactories = new List<Gtk.SignalListItemFactory> { factory };
			for (var i = 0; i < 20; i++)
			{
				collection.ItemTemplate = i % 2 == 0 ? new DataTemplate(() => new Label()) : null;
				AssertFactorySignals(factory, setup: false, bind: false, unbind: false, teardown: false);
				listView = Assert.IsType<Gtk.ListView>(((Gtk.ScrolledWindow)handler.PlatformView).GetChild());
				var replacement = Assert.IsType<Gtk.SignalListItemFactory>(listView.GetFactory());
				Assert.NotSame(factory, replacement);
				var templated = collection.ItemTemplate != null;
				AssertFactorySignals(replacement, setup: !templated, bind: true, unbind: templated, teardown: templated);
				factory = replacement;
				retiredFactories.Add(factory);
			}

			layoutHandler.SetVirtualView(layout);
			var widget = layoutHandler.PlatformView;
			var controllers = widget.ObserveControllers();
			var ownedControllers = Enumerable.Range(0, (int)controllers.GetNItems())
				.Select(i => controllers.GetObject((uint)i))
				.Where(controller => controller is Gtk.EventControllerMotion or Gtk.GestureClick or Gtk.EventControllerFocus)
				.Cast<Gtk.EventController>()
				.Where(controller => HasVisualStateSignals(controller))
				.ToArray();
			// Handlers own only the focus controller; PointerOver uses the cross-platform PointerGestureRecognizer.
			Assert.IsType<Gtk.EventControllerFocus>(Assert.Single(ownedControllers));

			((IElementHandler)handler).DisconnectHandler();
			((IElementHandler)layoutHandler).DisconnectHandler();
			Assert.All(retiredFactories, retired => AssertFactorySignals(retired,
				setup: false, bind: false, unbind: false, teardown: false));
			Assert.All(ownedControllers, controller =>
			{
				Assert.Null(controller.GetWidget());
				Assert.False(HasVisualStateSignals(controller));
			});
			((IElementHandler)handler).DisconnectHandler();

			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.KeepAlive(retiredFactories);
			GC.KeepAlive(ownedControllers);
			GC.KeepAlive(widget);
			GC.KeepAlive(controllers);
		}
		finally
		{
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			if (layout.Handler != null)
				((IElementHandler)layoutHandler).DisconnectHandler();
		}
	}

	static void AssertFactorySignals(Gtk.SignalListItemFactory factory, bool setup, bool bind, bool unbind, bool teardown)
	{
		var type = Gtk.SignalListItemFactory.GetGType();
		Assert.Equal(setup, HasSignal(factory, type, "setup"));
		Assert.Equal(bind, HasSignal(factory, type, "bind"));
		Assert.Equal(unbind, HasSignal(factory, type, "unbind"));
		Assert.Equal(teardown, HasSignal(factory, type, "teardown"));
	}

	void VerifyLayoutCallbackLifetime(IServiceProvider services, Gtk.Window window)
	{
		var handler = new LayoutHandler();
		handler.SetMauiContext(new MauiContext(services));
		using var paned = Gtk.Paned.New(Gtk.Orientation.Horizontal);
		using var sibling = Gtk.Label.New("Sibling pane");
		paned.SetEndChild(sibling);
		try
		{
			var disconnected = new CountingLayout();
			handler.SetVirtualView(disconnected);
			var disconnectedPanel = handler.PlatformView;
			window.SetChild(disconnectedPanel);
			Assert.Equal((0, 0), disconnected.Counts);
			((IElementHandler)handler).DisconnectHandler();
			window.SetChild(null);
			PumpThroughSentinel();
			Assert.Equal((0, 0), disconnected.Counts);
			Assert.Null(disconnectedPanel.CrossPlatformLayout);
			Assert.Null(((IElementHandler)handler).VirtualView);

			var superseded = new CountingLayout();
			handler.SetVirtualView(superseded);
			var panel = handler.PlatformView;
			var current = new CountingLayout();
			handler.SetVirtualView(current);
			Assert.Same(panel, handler.PlatformView);
			Assert.Same(current, panel.CrossPlatformLayout);
			paned.SetStartChild(panel);
			window.SetChild(paned);
			paned.SetPosition(160);
			// Swapping the window's child queues GTK's allocate pass on its frame
			// clock rather than the next idle round; a single PumpThroughSentinel()
			// can race ahead of that under CI's virtual display (observed as a real
			// CI failure: MeasureCount/ArrangeCount still 0 immediately after pump).
			// Wait for the actual condition instead, matching the pattern already
			// used below for the dirty-tick assertion.
			PumpUntil(() => current.MeasureCount > 0 && current.ArrangeCount > 0);
			Assert.Equal((0, 0), superseded.Counts);

			var sameBindingCounts = current.Counts;
			handler.SetVirtualView(current);
			Assert.Same(panel, handler.PlatformView);
			Assert.Equal(sameBindingCounts, current.Counts);
			window.SetDefaultSize(440, 320);
			// Same frame-clock-vs-idle race as above: a resize queues the allocate
			// pass asynchronously, so wait for the actual condition rather than
			// asserting immediately.
			PumpUntil(() => current.MeasureCount > sameBindingCounts.Measure && current.ArrangeCount > sameBindingCounts.Arrange);
			var beforePaned = current.Counts;
			paned.SetPosition(180);
			PumpUntil(() => current.MeasureCount > beforePaned.Measure && current.ArrangeCount > beforePaned.Arrange);
			var beforeTick = current.Counts;
			panel.LayoutDirty = true;
			PumpUntil(() => current.MeasureCount > beforeTick.Measure && current.ArrangeCount > beforeTick.Arrange);

			var retiredCounts = current.Counts;
			var replacement = new CountingLayout();
			handler.SetVirtualView(replacement);
			Assert.Same(panel, handler.PlatformView);
			Assert.Same(replacement, panel.CrossPlatformLayout);
			// SetVirtualView(replacement) queues a fresh layout pass on the frame
			// clock, same race as above: wait for it instead of a single blind
			// idle pump.
			PumpUntil(() => replacement.MeasureCount > 0 && replacement.ArrangeCount > 0);
			Assert.Equal(retiredCounts, current.Counts);
			var beforeResize = replacement.Counts;
			window.SetDefaultSize(460, 340);
			paned.SetPosition(200);
			PumpUntil(() => replacement.MeasureCount > beforeResize.Measure && replacement.ArrangeCount > beforeResize.Arrange);
			Assert.Equal(retiredCounts, current.Counts);

			var disconnectedCounts = replacement.Counts;
			((IElementHandler)handler).DisconnectHandler();
			Assert.Null(panel.CrossPlatformLayout);
			window.SetDefaultSize(480, 360);
			paned.SetPosition(220);
			panel.LayoutDirty = true;
			PumpThroughSentinel();
			Assert.Equal(disconnectedCounts, replacement.Counts);
			Assert.Equal(retiredCounts, current.Counts);
			Assert.Equal((0, 0), disconnected.Counts);
			Assert.Equal((0, 0), superseded.Counts);
			output.WriteLine("Layout callback lifetime passed: disconnect-before-pump and superseded bindings measured/arranged zero times; same/current bindings responded to resize, paned and dirty tick; retired counter deltas stayed zero.");
		}
		finally
		{
			if (((IElementHandler)handler).VirtualView != null)
				((IElementHandler)handler).DisconnectHandler();
			window.SetChild(null);
			paned.SetStartChild(null);
			paned.SetEndChild(null);
			window.SetDefaultSize(400, 300);
		}
	}

	sealed class CountingLayout : VerticalStackLayout, ICrossPlatformLayout
	{
		public int MeasureCount { get; set; }
		public int ArrangeCount { get; set; }
		public (int Measure, int Arrange) Counts => (MeasureCount, ArrangeCount);

		Size ICrossPlatformLayout.CrossPlatformMeasure(double widthConstraint, double heightConstraint)
		{
			MeasureCount++;
			return new Size(Math.Min(80, widthConstraint), Math.Min(40, heightConstraint));
		}

		Size ICrossPlatformLayout.CrossPlatformArrange(Rect bounds)
		{
			ArrangeCount++;
			return bounds.Size;
		}
	}

	static void PumpThroughSentinel()
	{
		var reached = false;
		var source = GLib.Functions.IdleAdd(200, () =>
		{
			reached = true;
			return false;
		});
		try
		{
			PumpUntil(() => reached);
		}
		finally
		{
			if (!reached)
				GLib.Functions.SourceRemove(source);
		}
	}

	static void PumpUntil(Func<bool> condition)
	{
		var timedOut = false;
		uint timeoutSource = 0;
		timeoutSource = GLib.Functions.TimeoutAdd(0, 10_000, () =>
		{
			timeoutSource = 0;
			timedOut = true;
			return false;
		});
		try
		{
			while (!condition() && !timedOut)
				GLib.MainContext.Default().Iteration(true);
			Assert.True(condition(), "GTK did not complete the queued lifecycle work before the deadline.");
		}
		finally
		{
			if (timeoutSource != 0)
				GLib.Functions.SourceRemove(timeoutSource);
		}
	}

	void VerifyGroupedHeaderRefresh(IServiceProvider services, Gtk.Window window, bool singlePass)
	{
		var created = new List<Label>();
		var connected = new List<DisconnectTrackingLabelHandler>();
		Label Track(Label label)
		{
			created.Add(label);
			label.HandlerChanged += (_, _) =>
			{
				if (label.Handler is DisconnectTrackingLabelHandler tracking && !connected.Contains(tracking))
					connected.Add(tracking);
			};
			return label;
		}
		var collection = new CollectionView();
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(services));
		try
		{
			handler.SetVirtualView(collection);
			window.SetChild(handler.PlatformView);
			collection.IsGrouped = true;
			collection.ItemTemplate = new DataTemplate(() =>
			{
				var label = Track(new Label());
				label.SetBinding(Label.TextProperty, ".");
				return label;
			});
			collection.GroupHeaderTemplate = new DataTemplate(() => Track(new Label { Text = "Initial one-pass header" }));
			var source = new TrackingGroupedSource(singlePass);
			collection.ItemsSource = source;

			bool HasAllocatedRows(string header) =>
				created.Count(view => view.Parent == collection && IsAllocated(view)) == 2 &&
				NativeLabelTexts(handler.PlatformView).Contains(header) &&
				NativeLabelTexts(handler.PlatformView).Contains("One-pass card");
			WaitUntil(() => HasAllocatedRows("Initial one-pass header"));
			Assert.Equal(1, source.EnumerationCount);
			var original = ((IVisualTreeElement)collection).GetVisualChildren().Cast<Label>().ToArray();
			Assert.Equal(2, original.Length);
			Assert.All(original, view => Assert.Same(collection, view.Parent));
			Assert.Contains(original, view => view.Text == "Initial one-pass header");
			Assert.Contains(original, view => view.Text == "One-pass card");
			var originalHandlers = connected.ToArray();
			Assert.Equal(2, originalHandlers.Length);
			Assert.All(originalHandlers, item => Assert.Equal(0, item.DisconnectCount));
			output.WriteLine($"Grouped header initial state: singlePass={singlePass}, allocated rows=2, enumerations={source.EnumerationCount}.");

			collection.GroupHeaderTemplate = new DataTemplate(() => Track(new Label { Text = "Replacement one-pass header" }));
			WaitUntil(() => HasAllocatedRows("Replacement one-pass header"),
				() => $"After GroupHeaderTemplate-only change (singlePass={singlePass}), expected allocated header and card; logical rows={((IVisualTreeElement)collection).GetVisualChildren().Count}, source enumerations={source.EnumerationCount}.");
			Assert.Same(source, collection.ItemsSource);
			Assert.All(original, view => Assert.Null(view.Parent));
			Assert.All(originalHandlers, item => Assert.Equal(1, item.DisconnectCount));
			Assert.Equal(2, ((IVisualTreeElement)collection).GetVisualChildren().Count);
			if (singlePass)
				Assert.Equal(1, source.EnumerationCount);
			output.WriteLine($"Grouped header refresh passed: singlePass={singlePass}, allocated rows=2, enumerations={source.EnumerationCount}.");
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			Assert.All(created, view => Assert.Null(view.Parent));
			Assert.All(connected, item => Assert.Equal(1, item.DisconnectCount));
		}
	}

	void VerifyTemplateRefreshState(IServiceProvider services, Gtk.Window window)
	{
		var created = new List<Label>();
		var connected = new List<DisconnectTrackingLabelHandler>();
		DataTemplate BoundTemplate() => new(() =>
		{
			var label = new Label();
			label.SetBinding(Label.TextProperty, ".");
			created.Add(label);
			label.HandlerChanged += (_, _) =>
			{
				if (label.Handler is DisconnectTrackingLabelHandler tracking && !connected.Contains(tracking))
					connected.Add(tracking);
			};
			return label;
		});
		var source = new System.Collections.ObjectModel.ObservableCollection<string> { "First", "Second" };
		var collection = new CollectionView
		{
			ItemsSource = source,
			ItemTemplate = BoundTemplate(),
			SelectionMode = SelectionMode.Single,
			EmptyView = "No cards",
		};
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(services));
		try
		{
			handler.SetVirtualView(collection);
			window.SetChild(handler.PlatformView);
			WaitUntil(() => created.Count(view => view.Parent == collection && IsAllocated(view)) == 2);
			collection.SelectedItem = source[1];
			var selected = collection.SelectedItem;
			var selectedItems = collection.SelectedItems;
			var changes = 0;
			collection.SelectionChanged += (_, _) => changes++;
			foreach (var templated in new[] { false, true })
			{
				collection.ItemTemplate = templated ? BoundTemplate() : null;
				WaitUntil(() => ((IVisualTreeElement)collection).GetVisualChildren().Count == (templated ? 2 : 0) &&
					NativeLabelTexts(handler.PlatformView).Contains("Second"));
				var list = Assert.IsType<Gtk.ListView>(((Gtk.ScrolledWindow)handler.PlatformView).GetChild());
				Assert.Equal(1u, Assert.IsType<Gtk.SingleSelection>(list.GetModel()).GetSelected());
				Assert.Same(selected, collection.SelectedItem);
				Assert.Same(selectedItems, collection.SelectedItems);
				Assert.Equal(0, changes);
			}
			var currentList = Assert.IsType<Gtk.ListView>(((Gtk.ScrolledWindow)handler.PlatformView).GetChild());
			Assert.IsType<Gtk.SingleSelection>(currentList.GetModel()).SetSelected(0);
			Assert.Equal("First", collection.SelectedItem);

			source.Clear();
			WaitUntil(() => NativeLabelTexts(handler.PlatformView).Contains("No cards"));
			collection.ItemTemplate = BoundTemplate();
			Assert.Equal("No cards", Assert.Single(NativeLabelTexts(handler.PlatformView)));
			source.Add("Third");
			WaitUntil(() => created.Any(view => view.Parent == collection && view.Text == "Third" && IsAllocated(view)));
			Assert.Same(source, collection.ItemsSource);
			Assert.Single(((IVisualTreeElement)collection).GetVisualChildren());
			output.WriteLine("Template refresh retained selection, empty view and observable updates.");
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			Assert.All(created, view => Assert.Null(view.Parent));
			Assert.All(connected, item => Assert.Equal(1, item.DisconnectCount));
		}
	}

	[GtkRuntimeFact]
	public void GridItemsLayout_PlacesSpanItemsSideBySide_AndReflowsWhenSpanChanges()
	{
		var layout = new GridItemsLayout(3, ItemsLayoutOrientation.Vertical);
		var labels = new List<Label>();
		var collection = new CollectionView
		{
			ItemsLayout = layout,
			ItemsSource = new[] { "A", "B", "C", "D", "E", "F" },
			ItemTemplate = LabelTemplate(labels),
		};
		RunInWindow(collection, 600, 400, handler =>
		{
			WaitUntil(() => labels.Count(l => IsShownIn(l, handler)) >= 6, () => $"Realized: {Describe(labels, handler)}");
			var a = BoundsOf("A", labels, handler);
			var b = BoundsOf("B", labels, handler);
			var c = BoundsOf("C", labels, handler);
			var d = BoundsOf("D", labels, handler);
			Assert.True(a.Y == b.Y && b.Y == c.Y && a.X < b.X && b.X < c.X, $"Expected A, B and C in one row: {Describe(labels, handler)}");
			Assert.True(d.Y > a.Y && Math.Abs(d.X - a.X) < 1, $"Expected D to start the second row: {Describe(labels, handler)}");
			Assert.True(b.X - a.X >= 150, $"Expected each cell to take a third of the width: {Describe(labels, handler)}");

			layout.Span = 2;
			WaitUntil(() => IsShownIn(Find("C", labels), handler) && BoundsOf("C", labels, handler).Y > BoundsOf("A", labels, handler).Y,
				() => $"Expected C to move to the second row after Span became 2: {Describe(labels, handler)}");
		});
	}

	[GtkRuntimeFact]
	public void GroupFooterTemplate_IsRenderedAfterEachGroup()
	{
		var collection = new CollectionView
		{
			IsGrouped = true,
			ItemsSource = new[] { new NamedGroup("G1") { "One" }, new NamedGroup("G2") { "Two" } },
			GroupFooterTemplate = new DataTemplate(() =>
			{
				var label = new Label();
				label.SetBinding(Label.TextProperty, new Binding(nameof(NamedGroup.Name), stringFormat: "End {0}"));
				return label;
			}),
		};
		RunInWindow(collection, 400, 400, handler =>
		{
			WaitUntil(() => NativeLabelTexts(handler.PlatformView).Contains("End G2"),
				() => $"Labels: {string.Join(", ", NativeLabelTexts(handler.PlatformView))}");
			var texts = NativeLabelTexts(handler.PlatformView).ToList();
			Assert.True(texts.IndexOf("One") < texts.IndexOf("End G1") && texts.IndexOf("End G1") < texts.IndexOf("G2"),
				$"Expected each footer after its group's items: {string.Join(", ", texts)}");
		});
	}

	[GtkRuntimeFact]
	public void HorizontalLinearLayout_SizesItemsToTheirContentWidth() =>
		AssertHorizontalItemsSizedToContent(LinearItemsLayout.Horizontal);

	[GtkRuntimeFact]
	public void HorizontalGridLayout_SizesItemsToTheirContentWidth() =>
		AssertHorizontalItemsSizedToContent(new GridItemsLayout(2, ItemsLayoutOrientation.Horizontal));

	[GtkRuntimeFact]
	public void HorizontalGridLayout_KeepsRequestedTemplateSize()
	{
		var roots = new List<Grid>();
		var collection = new CollectionView
		{
			ItemsLayout = new GridItemsLayout(3, ItemsLayoutOrientation.Horizontal),
			ItemsSource = Enumerable.Range(1, 12).Select(i => $"Item {i}").ToArray(),
			ItemTemplate = new DataTemplate(() =>
			{
				var label = new Label { BackgroundColor = Colors.Blue };
				label.SetBinding(Label.TextProperty, ".");
				var root = new Grid { WidthRequest = 200, HeightRequest = 100, RowDefinitions = { new RowDefinition(), new RowDefinition() } };
				root.Add(label, 0, 1);
				roots.Add(root);
				return root;
			}),
		};
		RunInWindow(collection, 800, 400, handler =>
		{
			WaitUntil(() => roots.Count(r => r.Handler?.PlatformView is Gtk.Widget { } w && w.GetMapped() && w.GetWidth() > 0) >= 6);
			WaitUntil(() => roots.Where(r => r.Handler?.PlatformView is Gtk.Widget { } w && w.GetMapped()).All(r => ((Gtk.Widget)r.Handler!.PlatformView!).GetWidth() >= 199
					&& ((Gtk.Widget)r.Handler!.PlatformView!).GetHeight() >= 99 && r.Children[0] is Label { Width: >= 199 }),
				() => string.Join("; ", roots.Where(r => r.Handler != null).Select(r => $"{((Gtk.Widget)r.Handler!.PlatformView!).GetWidth()}x{((Gtk.Widget)r.Handler!.PlatformView!).GetHeight()}")));
		});
	}

	static void AssertHorizontalItemsSizedToContent(IItemsLayout layout)
	{
		var labels = new List<Label>();
		var collection = new CollectionView
		{
			ItemsLayout = layout,
			ItemsSource = new[] { "First item", "Second item", "Third item" },
			ItemTemplate = LabelTemplate(labels),
		};
		RunInWindow(collection, 600, 200, handler =>
		{
			WaitUntil(() => labels.Count(l => IsShownIn(l, handler) && BoundsOf(l, handler).Width > 20) >= 3,
				() => $"Realized: {Describe(labels, handler)}");
			var first = BoundsOf("First item", labels, handler);
			var third = BoundsOf("Third item", labels, handler);
			Assert.True(third.X >= first.Right, $"Expected the items to extend horizontally: {Describe(labels, handler)}");
		});
	}

	[GtkRuntimeFact]
	public void ItemSpacing_SeparatesRows_AndFollowsLayoutChanges()
	{
		var layout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical) { ItemSpacing = 30 };
		var labels = new List<Label>();
		var collection = new CollectionView
		{
			ItemsLayout = layout,
			ItemsSource = new[] { "One", "Two" },
			ItemTemplate = LabelTemplate(labels),
		};
		RunInWindow(collection, 400, 400, handler =>
		{
			WaitUntil(() => labels.Count(l => IsShownIn(l, handler)) >= 2, () => $"Realized: {Describe(labels, handler)}");
			WaitUntil(() => BoundsOf("Two", labels, handler).Y - BoundsOf("One", labels, handler).Bottom >= 30,
				() => $"Expected 30px between the rows: {Describe(labels, handler)}");

			layout.ItemSpacing = 0;
			WaitUntil(() => BoundsOf("Two", labels, handler).Y - BoundsOf("One", labels, handler).Bottom < 30,
				() => $"Expected the spacing to go once ItemSpacing became 0: {Describe(labels, handler)}");
		});
	}

	[GtkRuntimeFact]
	public void UnboundedHeight_MeasuresToContent()
	{
		var labels = new List<Label>();
		var collection = new CollectionView
		{
			ItemsSource = Enumerable.Range(1, 10).Select(i => $"Item {i}").ToArray(),
			ItemTemplate = LabelTemplate(labels),
		};
		RunInWindow(collection, 400, 600, handler =>
		{
			WaitUntil(() => labels.Count(l => IsShownIn(l, handler)) >= 10, () => $"Realized: {Describe(labels, handler)}");
			// Ten rows of at least 20px each: a StackLayout parent must not cut the list to a fixed height.
			WaitUntil(() => handler.GetDesiredSize(400, double.PositiveInfinity).Height >= 200,
				() => $"Desired height was {handler.GetDesiredSize(400, double.PositiveInfinity).Height}.");
			Assert.True(handler.GetDesiredSize(400, 300).Height <= 300);
		});
	}

	[GtkRuntimeFact]
	public void SelectedItem_PutsItemViewIntoSelectedVisualState()
	{
		foreach (var layout in new IItemsLayout[] { LinearItemsLayout.Vertical, new GridItemsLayout(2, ItemsLayoutOrientation.Vertical) })
		{
			var labels = new List<Label>();
			var collection = new CollectionView
			{
				ItemsLayout = layout,
				SelectionMode = SelectionMode.Single,
				ItemsSource = new[] { "One", "Two", "Three" },
				ItemTemplate = LabelTemplate(labels, withSelectedState: true),
			};
			RunInWindow(collection, 400, 400, handler =>
			{
				WaitUntil(() => labels.Count(l => IsShownIn(l, handler)) >= 3, () => $"Realized: {Describe(labels, handler)}");
				collection.SelectedItem = "Two";
				WaitUntil(() => Find("Two", labels).BackgroundColor == Colors.Red, () => $"{layout}: Two was not shown as selected.");
				Assert.NotEqual(Colors.Red, Find("One", labels).BackgroundColor);

				collection.SelectedItem = "Three";
				WaitUntil(() => Find("Three", labels).BackgroundColor == Colors.Red && Find("Two", labels).BackgroundColor != Colors.Red,
					() => $"{layout}: selection did not move from Two to Three.");
			});
		}
	}

	sealed class NamedGroup(string name) : List<string>
	{
		public string Name { get; } = name;

		public override string ToString() => Name;
	}

	static DataTemplate LabelTemplate(List<Label> labels, bool withSelectedState = false) => new(() =>
	{
		var label = new Label();
		label.SetBinding(Label.TextProperty, ".");
		if (withSelectedState)
		{
			var selected = new VisualState { Name = VisualStateManager.CommonStates.Selected };
			selected.Setters.Add(new Setter { Property = VisualElement.BackgroundColorProperty, Value = Colors.Red });
			var group = new VisualStateGroup { Name = "CommonStates" };
			group.States.Add(new VisualState { Name = VisualStateManager.CommonStates.Normal });
			group.States.Add(selected);
			VisualStateManager.SetVisualStateGroups(label, new VisualStateGroupList { group });
		}
		labels.Add(label);
		return label;
	});

	[GtkRuntimeFact]
	public void ItemContentTallerThanItsRow_IsClippedToTheRow()
	{
		var collection = new CollectionView
		{
			ItemsSource = new[] { "only" },
			ItemTemplate = new DataTemplate(() =>
			{
				var top = new BoxView { Color = Colors.Red, HeightRequest = 30 };
				var bottom = new BoxView { Color = Colors.Red, HeightRequest = 30 };
				Grid.SetRow(bottom, 1);
				return new Grid { HeightRequest = 40, RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) }, Children = { top, bottom } };
			}),
		};
		RunInWindow(collection, 200, 200, handler =>
		{
			var root = handler.PlatformView;
			byte[]? pixels = null;
			string Pixel(int y) => pixels == null ? "none" : Convert.ToHexString(pixels.AsSpan((y * 200 + 20) * 4, 4));
			bool IsRed(int y) => pixels != null && pixels[(y * 200 + 20) * 4 + 2] > 200 && pixels[(y * 200 + 20) * 4] < 60;

			// The template asks for 40px but its rows need 60px. Item cells clip their content on
			// the other platforms, so the second box must not paint below the item's row.
			WaitUntil(() =>
			{
				pixels = Render(root, 200, 200);
				return IsRed(15);
			}, () => $"the item did not render: {Pixel(15)}");
			Assert.False(IsRed(55), $"The item painted outside its row: {Pixel(55)}");
		});
	}

	static byte[]? Render(Gtk.Widget root, int width, int height)
	{
		using var paintable = Gtk.WidgetPaintable.New(root);
		using var snapshot = Gtk.Snapshot.New();
		paintable.Snapshot(snapshot, width, height);
		var node = snapshot.ToNode();
		var renderer = root.GetNative()?.GetRenderer();
		if (node == null || renderer == null)
			return null;
		var bounds = Graphene.Rect.Alloc();
		bounds.Init(0, 0, width, height);
		using var texture = renderer.RenderTexture(node, bounds);
		if (texture.GetWidth() != width || texture.GetHeight() != height)
			return null;
		var pixels = new byte[width * height * 4];
		GtkTestTexture.Download(texture, pixels, (nuint)(width * 4));
		return pixels;
	}

	static void RunInWindow(CollectionView collection, int width, int height, Action<CollectionViewHandler> test)
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var handler = new CollectionViewHandler();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		window.SetDefaultSize(width, height);
		try
		{
			handler.SetVirtualView(collection);
			window.SetChild(handler.PlatformView);
			window.Present();
			test(handler);
		}
		finally
		{
			window.SetChild(null);
			if (collection.Handler != null)
				((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}
	}

	static Label Find(string text, List<Label> labels) =>
		labels.Last(l => l.Text == text && l.Handler != null);

	static bool IsShownIn(Label label, CollectionViewHandler handler) =>
		label.Handler?.PlatformView is Gtk.Widget widget && widget.GetMapped() && widget.GetWidth() > 0
			&& widget.ComputeBounds(handler.PlatformView, out _);

	static Rect BoundsOf(string text, List<Label> labels, CollectionViewHandler handler) =>
		BoundsOf(Find(text, labels), handler);

	static Rect BoundsOf(Label label, CollectionViewHandler handler)
	{
		Assert.True(((Gtk.Widget)label.Handler!.PlatformView!).ComputeBounds(handler.PlatformView, out var bounds));
		return new Rect(bounds.GetX(), bounds.GetY(), bounds.GetWidth(), bounds.GetHeight());
	}

	static string Describe(List<Label> labels, CollectionViewHandler handler) =>
		string.Join("; ", labels.Where(l => IsShownIn(l, handler)).Select(l => $"{l.Text}={BoundsOf(l, handler)}"));

	static bool IsAllocated(Label view) =>
		view.Handler is DisconnectTrackingLabelHandler handler &&
		handler.PlatformView.GetWidth() > 0 && handler.PlatformView.GetHeight() > 0;

	sealed class TrackingGroupedSource(bool singlePass) : System.Collections.IEnumerable
	{
		public int EnumerationCount { get; set; }

		public System.Collections.IEnumerator GetEnumerator()
		{
			EnumerationCount++;
			return singlePass && EnumerationCount > 1
				? Array.Empty<object>().GetEnumerator()
				: Groups().GetEnumerator();
		}

		static System.Collections.IEnumerable Groups()
		{
			yield return new[] { "One-pass card" };
		}
	}

	public sealed class DisconnectTrackingLabelHandler : LabelHandler
	{
		public int DisconnectCount { get; set; }

		protected override void DisconnectHandler(Gtk.Label platformView)
		{
			DisconnectCount++;
			base.DisconnectHandler(platformView);
		}
	}

	static IEnumerable<string> NativeLabelTexts(Gtk.Widget widget)
	{
		if (widget is Gtk.Label label)
			yield return label.GetText();
		for (var child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
			foreach (var text in NativeLabelTexts(child))
				yield return text;
	}

	static void WaitUntil(Func<bool> condition, Func<string>? failureMessage = null)
	{
		var timeout = Stopwatch.StartNew();
		while (!condition() && timeout.Elapsed < TimeSpan.FromSeconds(10))
		{
			while (GLib.MainContext.Default().Pending())
				GLib.MainContext.Default().Iteration(false);
			Thread.Sleep(10);
		}
		Assert.True(condition(), failureMessage?.Invoke() ?? "GTK did not realize the expected item before the timeout.");
	}
}
