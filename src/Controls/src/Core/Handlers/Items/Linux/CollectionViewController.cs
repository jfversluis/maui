#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Threading;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using Microsoft.Extensions.Logging;

namespace Microsoft.Maui.Controls.Handlers.Items;

/// <summary>
/// Gtk.ListView implementation behind the Linux items handlers. Header, footer and EmptyView are
/// list rows so the ListView stays the ScrolledWindow's direct child and keeps virtualization.
/// </summary>
internal sealed class CollectionViewController
{
	public CollectionViewController(ItemsView virtualView, IMauiContext mauiContext)
	{
		VirtualView = virtualView;
		MauiContext = mauiContext;
	}

	public ItemsView VirtualView { get; }

	public IMauiContext MauiContext { get; }

	public Gtk.ScrolledWindow PlatformView { get; private set; } = null!;

	int LayoutGeneration { get; set; }

	Gtk.ListView? _listView;
	Gtk.SignalListItemFactory? _factory;
	Gtk.StringList? _model;
	Gtk.SelectionModel? _selectionModel;
	bool _usesTemplateFactory;
	(object?, object?, object?, object?, object?, object?) _specialRowState;
	readonly List<object?> _items = [];
	// The enumerated ItemsSource, so a Header, Footer or EmptyView change can rebuild the rows
	// without enumerating the source again.
	readonly List<(object? Item, RowKind Kind, string Text)> _dataRows = [];
	// The list row that shows each entry of _dataRows; with a GridItemsLayout several items share a row.
	readonly List<int> _rowOfDataRow = [];
	readonly Dictionary<nint, List<(object? Item, Gtk.Widget Cell)>> _gridCells = [];
	// Header, footer and EmptyView are rows of the list itself: the ListView has to stay the
	// ScrolledWindow's direct child to keep virtualization, so they can't be widgets around it.
	// The views shown in the Header, Footer and EmptyView rows, whether the app passed them in or
	// they come from a template. They stay logical children of the CollectionView while set, keep
	// their state while rows recycle, and move to whichever list item shows the row.
	readonly Dictionary<SpecialRow, SpecialRowView> _specialViews = [];
	AllocationObserver? _viewportObserver;
	Gtk.Box? _emptyRowBox;
	readonly HashSet<int> _groupHeaderIndices = [];
	readonly Dictionary<nint, (Gtk.ListItem Item, CollectionView Owner, List<RealizedView> Views)> _realizedViews = [];
	Gtk.CssProvider? _spacingProvider;
	readonly string _spacingCssClass = $"maui-items-{Interlocked.Increment(ref s_spacingClassId)}";
	static int s_spacingClassId;
	WeakNotifyPropertyChangedProxy? _layoutProxy;
	PropertyChangedEventHandler? _layoutChanged;
	IItemsLayout? _observedLayout;
	bool _measuredUnbounded;
	bool _invalidateQueued;
	bool _updatingSelection;
	INotifyCollectionChanged? _observedCollection;
	readonly Dictionary<Gtk.Widget, AllocationObserver> _templateAllocations = [];


	public Gtk.ScrolledWindow CreatePlatformView()
	{
		var scrolled = Gtk.ScrolledWindow.New();
		scrolled.SetVexpand(true);
		scrolled.SetHexpand(true);
		scrolled.SetPolicy(Gtk.PolicyType.Automatic, Gtk.PolicyType.Automatic);
		// Prevent GTK from expanding ScrolledWindow to full content height —
		// MAUI drives sizing through PlatformArrange / SetSizeRequest.
		scrolled.SetPropagateNaturalHeight(false);

		_model = Gtk.StringList.New(null);

		RebuildListView();

		// ListView is the direct child of ScrolledWindow for proper virtualization
		scrolled.SetChild(_listView!);

		PlatformView = scrolled;
		return scrolled;
	}

	void RebuildListView()
	{
		if (_listView != null)
		{
			_listView.SetModel(null);
			_listView.SetFactory(null);
			ClearRealizedViews();
		}
		DisconnectFactory();
		ClearTemplateAllocations();

		var collectionView = VirtualView as CollectionView;
		_usesTemplateFactory = NeedsTemplateFactory(collectionView);
		_factory = _usesTemplateFactory ? BuildTemplateFactory() : BuildStringFactory();

		if (_selectionModel == null)
			_selectionModel = Gtk.NoSelection.New(_model);

		var newListView = Gtk.ListView.New(_selectionModel, _factory);
		if (collectionView?.ItemTemplate == null && collectionView?.GroupHeaderTemplate == null)
			newListView.AddCssClass("navigation-sidebar");
		newListView.SetVexpand(true);

		// Replace in the ScrolledWindow directly
		if (_listView != null)
			PlatformView?.SetChild(newListView);

		_listView = newListView;
	}

	Gtk.SignalListItemFactory BuildStringFactory()
	{
		var factory = Gtk.SignalListItemFactory.New();
		factory.OnSetup += OnStringSetup;
		factory.OnBind += OnStringBind;
		return factory;
	}

	void OnStringSetup(Gtk.SignalListItemFactory sender, Gtk.SignalListItemFactory.SetupSignalArgs args)
	{
		var listItem = (Gtk.ListItem)args.Object;
		var label = CreateItemLabel(string.Empty);
		label.AccessibleRole = Gtk.AccessibleRole.ListItem;

		// Add a one-time CSS provider for group header styling via CSS class
		var cssProvider = Gtk.CssProvider.New();
		cssProvider.LoadFromString("label.group-header { font-weight: bold; font-size: 13px; }");
		label.GetStyleContext().AddProvider(cssProvider, Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION);

		listItem.SetChild(label);
	}

	void OnStringBind(Gtk.SignalListItemFactory sender, Gtk.SignalListItemFactory.BindSignalArgs args)
	{
		var listItem = (Gtk.ListItem)args.Object;
		var label = (Gtk.Label)listItem.GetChild()!;
		var item = (Gtk.StringObject)listItem.GetItem()!;
		var idx = (int)listItem.GetPosition();

		label.SetText(item.GetString());

		// Toggle group header style via CSS class (avoids accumulating providers)
		if (_groupHeaderIndices.Contains(idx))
			label.AddCssClass("group-header");
		else
			label.RemoveCssClass("group-header");
	}

	static Gtk.Label CreateItemLabel(string text)
	{
		var label = Gtk.Label.New(text);
		label.SetHalign(Gtk.Align.Start);
		label.SetXalign(0f);
		label.SetMarginStart(12);
		label.SetMarginEnd(12);
		label.SetMarginTop(8);
		label.SetMarginBottom(8);
		return label;
	}

	Gtk.SignalListItemFactory BuildTemplateFactory()
	{
		var factory = Gtk.SignalListItemFactory.New();
		factory.OnBind += OnTemplateBind;
		factory.OnUnbind += OnTemplateUnbind;
		factory.OnTeardown += OnTemplateTeardown;
		return factory;
	}

	void OnTemplateBind(Gtk.SignalListItemFactory sender, Gtk.SignalListItemFactory.BindSignalArgs args)
	{
		var listItem = (Gtk.ListItem)args.Object;
		RemoveRealizedView(listItem);

		var idx = (int)listItem.GetPosition();
		if (idx < 0 || idx >= _items.Count)
			return;
		var dataItem = _items[idx];

		if (VirtualView is not CollectionView collectionView)
			return;

		// List items recycle, so reset what a Header, Footer or EmptyView row turned off.
		var isSpecialRow = dataItem is SpecialRow;
		listItem.SetSelectable(!isSpecialRow);
		// MAUI has no row activation, and an activatable row claims double presses from item gestures.
		listItem.SetActivatable(false);

		if (dataItem is SpecialRow specialRow)
		{
			BindSpecialRow(collectionView, specialRow, listItem);
			return;
		}

		// Check if this is a group header
		if (_groupHeaderIndices.Contains(idx))
		{
			var headerWidget = BuildGroupHeader(collectionView, dataItem, listItem);
			headerWidget.SetSizeRequest(-1, 36);
			listItem.SetChild(headerWidget);
			return;
		}

		if (dataItem is GroupFooterRow footer)
		{
			listItem.SetChild(BuildGroupFooter(collectionView, footer.Group, listItem));
			return;
		}

		if (dataItem is GridRow gridRow)
		{
			listItem.SetChild(BuildGridRow(collectionView, gridRow, listItem));
			return;
		}

		if (collectionView.ItemTemplate == null)
		{
			var label = CreateItemLabel(dataItem?.ToString() ?? string.Empty);
			label.AccessibleRole = Gtk.AccessibleRole.ListItem;
			listItem.SetChild(label);
			return;
		}

		try
		{
			var (nativeWidget, measuredHeight) = InflateTemplate(collectionView, dataItem, listItem);
			if (nativeWidget != null)
				listItem.SetChild(nativeWidget);
		}
		catch (Exception ex)
		{
			RemoveRealizedView(listItem);
			var fallback = Gtk.Label.New(dataItem?.ToString() ?? "(error)");
			fallback.SetHalign(Gtk.Align.Start);
			fallback.SetMarginStart(12);
			listItem.SetChild(fallback);
			MauiContext.CreateLogger<CollectionViewController>()?.LogWarning(ex, $"ItemTemplate error: {ex.Message}");
		}
	}

	void OnTemplateUnbind(Gtk.SignalListItemFactory sender, Gtk.SignalListItemFactory.UnbindSignalArgs args)
	{
		var listItem = (Gtk.ListItem)args.Object;
		if (listItem.GetChild() is { } child && _templateAllocations.Remove(child, out var observer))
			observer.Dispose();
		RemoveRealizedView(listItem);
	}

	void OnTemplateTeardown(Gtk.SignalListItemFactory sender, Gtk.SignalListItemFactory.TeardownSignalArgs args)
	{
		RemoveRealizedView((Gtk.ListItem)args.Object);
	}

	void DisconnectFactory()
	{
		if (_factory == null)
			return;
		// SetFactory(null) must run first so GTK can still unbind realized rows.
		// Only then disconnect the closures before releasing our factory owner.
		_factory.OnSetup -= OnStringSetup;
		_factory.OnBind -= OnStringBind;
		_factory.OnBind -= OnTemplateBind;
		_factory.OnUnbind -= OnTemplateUnbind;
		_factory.OnTeardown -= OnTemplateTeardown;
		_factory = null;
	}

	void RemoveRealizedView(Gtk.ListItem listItem)
	{
		_gridCells.Remove(listItem.Handle.DangerousGetHandle());
		if (_realizedViews.Remove(listItem.Handle.DangerousGetHandle(), out var entry))
		{
			foreach (var realized in entry.Views)
				entry.Owner.RemoveLogicalChild(realized.View);
			listItem.SetChild(null);
			foreach (var realized in entry.Views)
				realized.View.DisconnectHandlers();
			return;
		}
		listItem.SetChild(null);
	}

	void ClearRealizedViews()
	{
		var entries = _realizedViews.Values.ToArray();
		_realizedViews.Clear();
		_gridCells.Clear();
		foreach (var entry in entries)
		{
			foreach (var realized in entry.Views)
				entry.Owner.RemoveLogicalChild(realized.View);
			entry.Item.SetChild(null);
			foreach (var realized in entry.Views)
				realized.View.DisconnectHandlers();
		}
	}

	Gtk.Widget BuildGroupHeader(CollectionView collectionView, object? groupData, Gtk.ListItem listItem)
	{
		// Try GroupHeaderTemplate first — inflate via handler pipeline
		if (collectionView.GroupHeaderTemplate != null && MauiContext != null)
		{
			try
			{
				var content = collectionView.GroupHeaderTemplate.CreateContent();
				if (content is View mauiView)
				{
					mauiView.BindingContext = groupData;
					return InflateView(mauiView, collectionView, listItem).widget;
				}
			}
			catch (Exception ex)
			{
				RemoveRealizedView(listItem);
				MauiContext.CreateLogger<CollectionViewController>()?.LogWarning(ex, $"GroupHeaderTemplate error: {ex.Message}");
			}
		}

		// Default group header: bold label with separator
		var headerBox = Gtk.Box.New(Gtk.Orientation.Vertical, 2);
		headerBox.SetHexpand(true);

		var label = Gtk.Label.New(groupData?.ToString() ?? "Group");
		label.SetHalign(Gtk.Align.Start);
		label.SetMarginStart(12);
		label.SetMarginTop(8);
		label.SetMarginBottom(4);
		var cssProvider = Gtk.CssProvider.New();
		cssProvider.LoadFromString("label { font-weight: bold; font-size: 13px; color: @theme_selected_bg_color; }");
		label.GetStyleContext().AddProvider(cssProvider, Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION);
		headerBox.Append(label);

		var sep = Gtk.Separator.New(Gtk.Orientation.Horizontal);
		headerBox.Append(sep);

		return headerBox;
	}

	Gtk.Widget? BuildGroupFooter(CollectionView collectionView, object? groupData, Gtk.ListItem listItem)
	{
		try
		{
			var template = collectionView.GroupFooterTemplate;
			var content = template is DataTemplateSelector selector
				? selector.SelectTemplate(groupData, collectionView)?.CreateContent()
				: template?.CreateContent();
			if (content is View mauiView)
			{
				mauiView.BindingContext = groupData;
				return InflateView(mauiView, collectionView, listItem).widget;
			}
		}
		catch (Exception ex)
		{
			RemoveRealizedView(listItem);
			MauiContext.CreateLogger<CollectionViewController>()?.LogWarning(ex, $"GroupFooterTemplate error: {ex.Message}");
		}
		return null;
	}

	const string GridCellCssClass = "maui-collectionview-cell";
	const string SelectedGridCellCssClass = "maui-collectionview-cell-selected";
	static bool s_gridCssInstalled;

	// A GridItemsLayout row: Span cells side by side (or stacked, for a horizontal grid), sharing
	// the row's length equally like the other platforms' grid layouts.
	Gtk.Widget BuildGridRow(CollectionView collectionView, GridRow row, Gtk.ListItem listItem)
	{
		InstallGridCss();
		var layout = (GridItemsLayout)collectionView.ItemsLayout;
		var horizontal = layout.Orientation == ItemsLayoutOrientation.Horizontal;
		var spacing = (int)Math.Round(horizontal ? layout.VerticalItemSpacing : layout.HorizontalItemSpacing);
		var box = Gtk.Box.New(horizontal ? Gtk.Orientation.Vertical : Gtk.Orientation.Horizontal, Math.Max(spacing, 0));
		box.SetHomogeneous(true);
		box.SetHexpand(!horizontal);
		box.SetVexpand(horizontal);

		var cells = new List<(object? Item, Gtk.Widget Cell)>();
		foreach (var item in row.Items)
		{
			var cell = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			cell.AddCssClass(GridCellCssClass);
			cell.AccessibleRole = Gtk.AccessibleRole.ListItem;
			cell.SetHexpand(!horizontal);
			cell.SetVexpand(horizontal);
			Gtk.Widget? content = null;
			if (collectionView.ItemTemplate == null)
			{
				content = CreateItemLabel(item?.ToString() ?? string.Empty);
			}
			else
			{
				try
				{
					content = InflateTemplate(collectionView, item, listItem, layout.Span).widget;
				}
				catch (Exception ex)
				{
					content = CreateItemLabel(item?.ToString() ?? "(error)");
					MauiContext.CreateLogger<CollectionViewController>()?.LogWarning(ex, $"ItemTemplate error: {ex.Message}");
				}
			}
			if (content != null)
				cell.Append(content);

			var click = Gtk.GestureClick.New();
			var cellItem = item;
			click.OnReleased += (_, _) => OnGridCellActivated(cellItem);
			cell.AddController(click);
			if (IsSelected(collectionView, item))
				cell.AddCssClass(SelectedGridCellCssClass);
			cells.Add((item, cell));
			box.Append(cell);
		}

		// Keep a partial last row's cells the same size as the full rows' cells.
		for (var i = row.Items.Length; i < layout.Span; i++)
		{
			var filler = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			filler.SetHexpand(!horizontal);
			filler.SetVexpand(horizontal);
			box.Append(filler);
		}

		_gridCells[listItem.Handle.DangerousGetHandle()] = cells;
		return box;
	}

	static void InstallGridCss()
	{
		if (s_gridCssInstalled || Gdk.Display.GetDefault() is not { } display)
			return;
		var provider = Gtk.CssProvider.New();
		provider.LoadFromString($".{SelectedGridCellCssClass} {{ background-color: alpha(@theme_selected_bg_color, 0.35); }}");
		Gtk.StyleContext.AddProviderForDisplay(display, provider, Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION);
		s_gridCssInstalled = true;
	}

	void OnGridCellActivated(object? item)
	{
		if (VirtualView is not CollectionView collectionView || item == null)
			return;
		switch (collectionView.SelectionMode)
		{
			case SelectionMode.Single:
				collectionView.SelectedItem = item;
				break;
			case SelectionMode.Multiple:
				var selected = collectionView.SelectedItems?.ToList() ?? [];
				if (!selected.Remove(item))
					selected.Add(item);
				collectionView.SelectedItems = selected;
				break;
		}
	}

	static bool IsSelected(CollectionView collectionView, object? item) => item != null && collectionView.SelectionMode switch
	{
		SelectionMode.Single => Equals(collectionView.SelectedItem, item),
		SelectionMode.Multiple => collectionView.SelectedItems?.Contains(item) == true,
		_ => false,
	};

	// Puts realized item views into the Selected or Normal visual state, and marks selected grid
	// cells, like the other platforms do when the selection changes.
	void UpdateSelectionVisuals(CollectionView collectionView)
	{
		foreach (var entry in _realizedViews.Values.ToArray())
		{
			foreach (var realized in entry.Views)
			{
				if (realized.IsItem)
					VisualStateManager.GoToState(realized.View, IsSelected(collectionView, realized.Item)
						? VisualStateManager.CommonStates.Selected
						: VisualStateManager.CommonStates.Normal);
			}
		}
		foreach (var cells in _gridCells.Values)
		{
			foreach (var (item, cell) in cells)
			{
				if (IsSelected(collectionView, item))
					cell.AddCssClass(SelectedGridCellCssClass);
				else
					cell.RemoveCssClass(SelectedGridCellCssClass);
			}
		}
	}

	sealed class GroupFooterRow(object? group)
	{
		public object? Group { get; } = group;
	}

	sealed class GridRow(object?[] items)
	{
		public object?[] Items { get; } = items;
	}

	enum RowKind
	{
		Item,
		GroupHeader,
		GroupFooter,
	}

	sealed class SpecialRow(string name)
	{
		public override string ToString() => name;
	}

	static readonly SpecialRow HeaderRow = new("Header");
	static readonly SpecialRow FooterRow = new("Footer");
	static readonly SpecialRow EmptyRow = new("EmptyView");

	static bool HasContent(object? content, DataTemplate? template) => content != null || template != null;

	static bool NeedsTemplateFactory(CollectionView? cv) => cv != null &&
		(cv.ItemTemplate != null || cv.GroupHeaderTemplate != null
			|| (cv.IsGrouped && cv.GroupFooterTemplate != null)
			|| GridSpan(cv) > 1
			|| HasContent(cv.Header, cv.HeaderTemplate)
			|| HasContent(cv.Footer, cv.FooterTemplate)
			|| HasContent(cv.EmptyView, cv.EmptyViewTemplate));

	static (object? Content, DataTemplate? Template) GetSpecialRowContent(CollectionView cv, SpecialRow row)
	{
		if (row == HeaderRow)
			return (cv.Header, cv.HeaderTemplate);
		if (row == FooterRow)
			return (cv.Footer, cv.FooterTemplate);
		return (cv.EmptyView, cv.EmptyViewTemplate);
	}

	sealed class SpecialRowView(View view, CollectionView owner, object source)
	{
		public View View { get; } = view;
		public CollectionView Owner { get; } = owner;
		// The Header/Footer/EmptyView value, or its template and content, the view was made from.
		public object Source { get; } = source;
		public Gtk.ListItem? Item { get; set; }
	}

	const string EmptyRowCssClass = "maui-collectionview-empty-row";

	void BindSpecialRow(CollectionView collectionView, SpecialRow row, Gtk.ListItem listItem)
	{
		try
		{
			if (!_specialViews.ContainsKey(row))
				UpdateSpecialView(collectionView, row);

			Gtk.Widget? widget = null;
			if (_specialViews.TryGetValue(row, out var entry))
			{
				// Rows recycle: take the view from wherever it was shown last.
				if (entry.View.Handler?.MauiContext == MauiContext && entry.View.Handler?.PlatformView is Gtk.Widget current)
					DetachSpecialWidget(entry, current);
				widget = row == EmptyRow ? BuildEmptyRow(entry.View, null) : SizeRowView(entry.View).widget;
				entry.Item = listItem;
			}
			else if (GetSpecialRowContent(collectionView, row).Content is { } content and not View)
			{
				var label = CreateItemLabel(content.ToString() ?? string.Empty);
				if (row == EmptyRow)
				{
					label.SetHalign(Gtk.Align.Center);
					label.SetXalign(0.5f);
					label.SetWrap(true);
					label.SetJustify(Gtk.Justification.Center);
					label.SetMarginTop(24);
					label.SetMarginBottom(24);
					widget = BuildEmptyRow(null, label);
				}
				else
				{
					widget = label;
				}
			}

			listItem.SetChild(widget);
		}
		catch (Exception ex)
		{
			RemoveRealizedView(listItem);
			MauiContext.CreateLogger<CollectionViewController>()?.LogWarning(ex, $"{row} error: {ex.Message}");
		}
	}

	void DetachSpecialWidget(SpecialRowView entry, Gtk.Widget widget)
	{
		if (widget.GetParent() is Gtk.Box box && box.HasCssClass(EmptyRowCssClass))
		{
			if (_templateAllocations.Remove(box, out var boxObserver))
				boxObserver.Dispose();
			box.Remove(widget);
		}
		else if (entry.Item?.GetChild() == widget)
		{
			if (_templateAllocations.Remove(widget, out var observer))
				observer.Dispose();
			entry.Item.SetChild(null);
		}
		entry.Item = null;
	}

	// The EmptyView row fills the viewport under the header and footer, like the other platforms,
	// and places the view in it by its HorizontalOptions and VerticalOptions.
	Gtk.Box BuildEmptyRow(View? view, Gtk.Widget? label)
	{
		var box = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
		box.AddCssClass(EmptyRowCssClass);
		box.SetHexpand(true);
		box.SetSizeRequest(-1, EmptyRowHeight());
		_emptyRowBox = box;

		if (view == null)
		{
			label!.SetValign(Gtk.Align.Center);
			label.SetVexpand(true);
			box.Append(label);
			return box;
		}

		if (MauiContext == null)
			throw new InvalidOperationException("MauiContext not set.");

		var nativeWidget = view.Handler?.MauiContext == MauiContext && view.Handler.PlatformView is Gtk.Widget existing
			? existing
			: (Gtk.Widget)view.ToPlatform(MauiContext);
		LayoutPanel.MarkExternallyManaged(nativeWidget);
		DisableVexpandRecursive(nativeWidget);
		var margin = ApplyRootMargin(nativeWidget, view);

		var fillWidth = view.HorizontalOptions.Alignment == LayoutAlignment.Fill;
		var fillHeight = view.VerticalOptions.Alignment == LayoutAlignment.Fill;
		nativeWidget.SetHalign(ToGtkAlign(view.HorizontalOptions.Alignment));
		nativeWidget.SetValign(ToGtkAlign(view.VerticalOptions.Alignment));
		nativeWidget.SetHexpand(fillWidth);
		// The row box only hands extra height to expanding children, so always expand and let
		// Valign place the EmptyView (Start, Center, End or Fill) within the viewport-tall row.
		nativeWidget.SetVexpand(true);

		var initialWidth = _listView?.GetAllocatedWidth() ?? 400;
		if (initialWidth <= 0)
			initialWidth = 400;
		var initial = ((IView)view).Measure(initialWidth, double.PositiveInfinity);
		nativeWidget.SetSizeRequest(fillWidth ? -1 : ContentLength(initial.Width, margin.HorizontalThickness), ContentLength(initial.Height, margin.VerticalThickness));
		box.Append(nativeWidget);

		_templateAllocations[box] = new AllocationObserver(box, (width, height) =>
		{
			var generation = LayoutGeneration;
			box.SetSizeRequest(-1, EmptyRowHeight(width));

			view.InvalidateMeasure();
			var measured = ((IView)view).Measure(width, double.PositiveInfinity);
			if (generation != LayoutGeneration || !_templateAllocations.ContainsKey(box))
				return;
			var viewWidth = fillWidth ? width : Math.Min(width, (int)Math.Ceiling(measured.Width));
			var viewHeight = Math.Max((int)Math.Ceiling(measured.Height), 1);
			((IView)view).Arrange(new Rect(0, 0, viewWidth, fillHeight ? Math.Max(viewHeight, height) : viewHeight));
			nativeWidget.SetSizeRequest(fillWidth ? -1 : ContentLength(viewWidth, margin.HorizontalThickness), ContentLength(viewHeight, margin.VerticalThickness));
		}, null);

		return box;
	}

	static Gtk.Align ToGtkAlign(LayoutAlignment alignment) => alignment switch
	{
		LayoutAlignment.Start => Gtk.Align.Start,
		LayoutAlignment.Center => Gtk.Align.Center,
		LayoutAlignment.End => Gtk.Align.End,
		_ => Gtk.Align.Fill,
	};

	int EmptyRowHeight(int width = 0)
	{
		var height = PlatformView?.GetAllocatedHeight() ?? 0;
		if (width <= 0)
			width = _listView?.GetAllocatedWidth() ?? 400;
		if (width <= 0)
			width = 400;

		if (VirtualView is CollectionView collectionView)
		{
			height -= SpecialRowHeight(collectionView, HeaderRow, width);
			height -= SpecialRowHeight(collectionView, FooterRow, width);
		}

		return Math.Max(height, 0);
	}

	int SpecialRowHeight(CollectionView collectionView, SpecialRow row, int width)
	{
		if (_specialViews.TryGetValue(row, out var entry))
		{
			if (entry.View.Handler?.PlatformView is Gtk.Widget widget && widget.GetAllocatedHeight() > 0)
				return widget.GetAllocatedHeight();

			var measured = ((IView)entry.View).Measure(width, double.PositiveInfinity);
			return Math.Max((int)Math.Ceiling(measured.Height), 20);
		}

		var (content, _) = GetSpecialRowContent(collectionView, row);
		if (content == null || content is View)
			return 0;

		using var label = CreateItemLabel(content.ToString() ?? string.Empty);
		label.Measure(Gtk.Orientation.Vertical, width, out _, out var naturalHeight, out _, out _);
		return naturalHeight;
	}

	void OnViewportAllocated(int width, int height)
	{
		if (_emptyRowBox is { } box && box.GetParent() != null)
			box.SetSizeRequest(-1, EmptyRowHeight());
	}

	// Creates the view for a Header, Footer or EmptyView, or keeps the current one when its source
	// hasn't changed. A View value wins over a template, like on Windows.
	void UpdateSpecialView(CollectionView collectionView, SpecialRow row)
	{
		var (content, template) = GetSpecialRowContent(collectionView, row);
		// Like iOS, a selector is not asked to choose a template for a missing Header/Footer/EmptyView value.
		object? source = content is View ? content
			: template != null && (content != null || template is not DataTemplateSelector) ? (template, content)
			: null;

		_specialViews.TryGetValue(row, out var current);
		if (current != null && current.Owner == collectionView && Equals(current.Source, source))
			return;
		if (current != null)
			ReleaseSpecialView(row, current);
		if (source == null)
			return;

		var view = content as View;
		if (view == null)
		{
			try
			{
				var selected = template is DataTemplateSelector selector ? selector.SelectTemplate(content, collectionView) : template;
				view = selected?.CreateContent() as View;
			}
			catch (Exception ex)
			{
				MauiContext.CreateLogger<CollectionViewController>()?.LogWarning(ex, $"{row} template error: {ex.Message}");
			}
			if (view == null)
				return;
			// Without content, a template inherits the CollectionView's BindingContext, like the other platforms.
			if (content != null)
				view.BindingContext = content;
		}

		collectionView.AddLogicalChild(view);
		_specialViews[row] = new SpecialRowView(view, collectionView, source);
	}

	void ReleaseSpecialView(SpecialRow row, SpecialRowView entry)
	{
		_specialViews.Remove(row);
		if (entry.View.Handler?.PlatformView is Gtk.Widget widget)
			DetachSpecialWidget(entry, widget);
		entry.Owner.RemoveLogicalChild(entry.View);
		entry.View.DisconnectHandlers();
	}

	void ReleaseSpecialViews()
	{
		foreach (var (row, entry) in _specialViews.ToArray())
			ReleaseSpecialView(row, entry);
	}

	object? DataItemAt(int index) =>
		index >= 0 && index < _items.Count && _items[index] is not (SpecialRow or GroupFooterRow or GridRow) ? _items[index] : null;

	int RowIndexOf(object? item)
	{
		if (item == null)
			return -1;
		for (var i = 0; i < _items.Count; i++)
		{
			if (_items[i] is GridRow gridRow ? Array.IndexOf(gridRow.Items, item) >= 0 : !_groupHeaderIndices.Contains(i) && Equals(_items[i], item))
				return i;
		}
		return -1;
	}

	static int GridSpan(CollectionView collectionView) =>
		collectionView.ItemsLayout is GridItemsLayout grid ? Math.Max(grid.Span, 1) : 1;

	bool IsHorizontal => VirtualView is StructuredItemsView { ItemsLayout: ItemsLayout { Orientation: ItemsLayoutOrientation.Horizontal } };

	void ReloadRows(CollectionView collectionView, bool force = false)
	{
		if (_listView == null)
			return;
		if (_usesTemplateFactory != NeedsTemplateFactory(collectionView))
		{
			RebuildListView();
			ApplyItemsLayout(collectionView);
			MapAccessibility(this, collectionView);
		}
		else if (!force && Equals(_specialRowState, GetSpecialRowState(collectionView)))
		{
			return;
		}
		PopulateRows(collectionView);
	}

	static (object?, object?, object?, object?, object?, object?) GetSpecialRowState(CollectionView cv) =>
		(cv.Header, cv.HeaderTemplate, cv.Footer, cv.FooterTemplate, cv.EmptyView, cv.EmptyViewTemplate);

	/// <summary>
	/// Inflates a DataTemplate item using the standard MAUI handler pipeline.
	/// Each view gets its proper handler (BorderHandler, LayoutHandler, etc.)
	/// rather than being manually reconstructed as GTK widgets.
	/// </summary>
	(Gtk.Widget? widget, int height) InflateTemplate(CollectionView collectionView, object? dataItem, Gtk.ListItem listItem, int span = 1)
	{
		var template = collectionView.ItemTemplate;
		var content = template is DataTemplateSelector selector
			? selector.SelectTemplate(dataItem, collectionView)?.CreateContent()
			: template?.CreateContent();

		if (content is not View mauiView)
			return (null, 0);

		mauiView.BindingContext = dataItem;
		return InflateView(mauiView, collectionView, listItem, isItem: true, dataItem, span);
	}

	/// <summary>
	/// Converts a MAUI View to a native GTK widget using ToPlatform, then measures
	/// and sizes it so GTK's layout engine gives the row correct height.
	/// </summary>
	(Gtk.Widget widget, int height) InflateView(View mauiView, CollectionView owner, Gtk.ListItem listItem, bool isItem = false, object? dataItem = null, int span = 1)
	{
		if (MauiContext == null)
			throw new InvalidOperationException("MauiContext not set.");

		var key = listItem.Handle.DangerousGetHandle();
		if (!_realizedViews.TryGetValue(key, out var entry))
			_realizedViews[key] = entry = (listItem, owner, []);
		entry.Views.Add(new RealizedView(mauiView, dataItem, isItem));
		owner.AddLogicalChild(mauiView);
		var result = SizeRowView(mauiView, span);
		// Item cells clip their content on the other platforms; without this, a template taller
		// than its requested height paints over the following rows.
		if (isItem)
			result.widget.SetOverflow(Gtk.Overflow.Hidden);
		if (isItem && IsSelected(owner, dataItem))
			VisualStateManager.GoToState(mauiView, VisualStateManager.CommonStates.Selected);
		return result;
	}

	readonly record struct RealizedView(View View, object? Item, bool IsItem);

	(Gtk.Widget widget, int height) SizeRowView(View mauiView, int span = 1)
	{
		if (MauiContext == null)
			throw new InvalidOperationException("MauiContext not set.");

		// Use the standard MAUI handler pipeline to create native widget. A Header, Footer or
		// EmptyView view keeps its handler while rows recycle, so reuse its platform view.
		var nativeWidget = mauiView.Handler?.MauiContext == MauiContext && mauiView.Handler.PlatformView is Gtk.Widget existing
			? existing
			: (Gtk.Widget)mauiView.ToPlatform(MauiContext);

		// Mark all GtkLayoutPanels in this tree as externally managed
		// so LayoutHandler's idle/tick callbacks don't override our sizing
		LayoutPanel.MarkExternallyManaged(nativeWidget);

		DisableVexpandRecursive(nativeWidget);
		var margin = ApplyRootMargin(nativeWidget, mauiView);
		if (_templateAllocations.Remove(nativeWidget, out var previousObserver))
			previousObserver.Dispose();

		// A horizontal list sizes its items' widths to their content within the list's height;
		// a vertical one sizes heights within the width. GTK owns the other length, so a fixed
		// request there would pin the first allocation and keep items clipped after a resize.
		var horizontal = IsHorizontal;
		var crossLength = horizontal ? PlatformView?.GetAllocatedHeight() ?? 0 : _listView?.GetAllocatedWidth() ?? 0;
		if (crossLength <= 0)
			crossLength = 400;
		crossLength = Math.Max(crossLength / Math.Max(span, 1), 1);

		var desiredSize = horizontal
			? mauiView.Measure(double.PositiveInfinity, crossLength)
			: mauiView.Measure(crossLength, double.PositiveInfinity);
		var length = Math.Max((int)(horizontal ? desiredSize.Width : desiredSize.Height), 20);

		if (horizontal)
		{
			nativeWidget.SetSizeRequest(ContentLength(length, margin.HorizontalThickness), -1);
			// A layout panel sized by MAUI has no natural height of its own, so the item fills the
			// list's height and MAUI arranges it within that.
			nativeWidget.SetVexpand(true);
		}
		else
		{
			nativeWidget.SetSizeRequest(-1, ContentLength(length, margin.VerticalThickness));
			nativeWidget.SetHexpand(true);
		}

		_templateAllocations[nativeWidget] = new AllocationObserver(nativeWidget, (width, height) =>
		{
			var generation = LayoutGeneration;
			mauiView.InvalidateMeasure();
			if (generation != LayoutGeneration || !_templateAllocations.ContainsKey(nativeWidget))
				return;
			var view = (IView)mauiView;
			// GTK allocates the widget inside its margins; MAUI measures and arranges including them.
			var outerWidth = width + margin.HorizontalThickness;
			var outerHeight = height + margin.VerticalThickness;
			var measured = horizontal
				? view.Measure(double.PositiveInfinity, outerHeight)
				: view.Measure(outerWidth, double.PositiveInfinity);
			if (generation != LayoutGeneration || !_templateAllocations.ContainsKey(nativeWidget))
				return;
			var rowLength = Math.Max((int)Math.Ceiling(horizontal ? measured.Width : measured.Height), 20);
			view.Arrange(horizontal ? new Rect(0, 0, rowLength, outerHeight) : new Rect(0, 0, outerWidth, rowLength));
			if (generation != LayoutGeneration || !_templateAllocations.ContainsKey(nativeWidget))
				return;
			if (horizontal)
				nativeWidget.SetSizeRequest(ContentLength(rowLength, margin.HorizontalThickness), -1);
			else
				nativeWidget.SetSizeRequest(-1, ContentLength(rowLength, margin.VerticalThickness));
			QueueUnboundedRemeasure();
		}, MauiContext.CreateLogger<CollectionViewController>());

		return (nativeWidget, length);
	}

	// A templated root is hosted directly in a GTK row rather than in a MAUI layout, so GTK
	// applies its Margin, as a parent layout does on the other platforms.
	static Thickness ApplyRootMargin(Gtk.Widget widget, View view)
	{
		var margin = view.Margin;
		var applied = new Thickness(
			Math.Max(0, Math.Round(margin.Left)),
			Math.Max(0, Math.Round(margin.Top)),
			Math.Max(0, Math.Round(margin.Right)),
			Math.Max(0, Math.Round(margin.Bottom)));
		widget.SetMarginStart((int)applied.Left);
		widget.SetMarginTop((int)applied.Top);
		widget.SetMarginEnd((int)applied.Right);
		widget.SetMarginBottom((int)applied.Bottom);
		return applied;
	}

	static int ContentLength(double length, double margin) =>
		Math.Max((int)Math.Ceiling(length - margin), 1);

	void ClearTemplateAllocations()
	{
		foreach (var observer in _templateAllocations.Values)
			observer.Dispose();
		_templateAllocations.Clear();
	}

	static void DisableVexpandRecursive(Gtk.Widget widget)
	{
		widget.SetVexpand(false);
		if (widget is Gtk.Fixed fixedContainer)
		{
			var child = fixedContainer.GetFirstChild();
			while (child != null)
			{
				DisableVexpandRecursive(child);
				child = child.GetNextSibling();
			}
		}
	}

	public void Connect(Gtk.ScrolledWindow platformView)
	{
		HookSelectionChanged();

		if (VirtualView is CollectionView cv)
			cv.ScrollToRequested += OnScrollToRequested;

		_viewportObserver = new AllocationObserver(platformView, OnViewportAllocated, null);
	}

	public void Disconnect(Gtk.ScrolledWindow platformView)
	{
		LayoutGeneration++;
		if (VirtualView is CollectionView cv)
			cv.ScrollToRequested -= OnScrollToRequested;

		_viewportObserver?.Dispose();
		_viewportObserver = null;
		_layoutProxy?.Unsubscribe();
		_layoutProxy = null;
		_observedLayout = null;
		RemoveSpacingProvider();
		_emptyRowBox = null;
		UnhookCollectionChanged();
		UnhookSelectionChanged();
		_listView?.SetModel(null);
		_listView?.SetFactory(null);
		ClearRealizedViews();
		DisconnectFactory();
		ReleaseSpecialViews();
		ClearTemplateAllocations();

	}

	void OnScrollToRequested(object? sender, ScrollToRequestEventArgs e)
	{
		if (_listView == null)
			return;

		int index = -1;

		if (e.Mode == ScrollToMode.Position)
		{
			var dataIndex = e.Index;
			if (e.GroupIndex >= 0)
			{
				if (VirtualView is not CollectionView { IsGrouped: true })
					return;

				var groupHeaders = _dataRows
					.Select((row, rowIndex) => (row.Kind, rowIndex))
					.Where(row => row.Kind == RowKind.GroupHeader)
					.Select(row => row.rowIndex)
					.ToList();
				if (e.GroupIndex >= groupHeaders.Count)
					return;

				var groupStart = groupHeaders[e.GroupIndex] + 1;
				var groupEnd = groupStart;
				while (groupEnd < _dataRows.Count && _dataRows[groupEnd].Kind == RowKind.Item)
					groupEnd++;
				if (e.Index < 0 || groupStart + e.Index >= groupEnd)
					return;
				dataIndex = groupStart + e.Index;
			}
			else if (e.Index < 0 || e.Index >= _dataRows.Count)
			{
				return;
			}

			index = dataIndex < _rowOfDataRow.Count ? _rowOfDataRow[dataIndex] : -1;
		}
		else if (e.Item != null)
		{
			index = RowIndexOf(e.Item);
		}

		if (index < 0 || index >= _items.Count)
			return;

		_listView.ScrollTo((uint)index, Gtk.ListScrollFlags.None, null);
	}

	public Size GetDesiredSize(double widthConstraint, double heightConstraint)
	{
		var ve = VirtualView as Microsoft.Maui.Controls.View;

		// A scrollable view fills the width it's given. Echoing its own allocated width would
		// keep the first (often 1px) allocation forever when the parent sizes to its content.
		double width;
		if (ve != null && ve.WidthRequest >= 0)
			width = ve.WidthRequest;
		else if (!double.IsInfinity(widthConstraint))
			width = widthConstraint;
		else
			width = Math.Max(PlatformView.GetAllocatedWidth(), 1);
		width = Math.Min(width, widthConstraint);

		// Honour explicit HeightRequest
		if (ve != null && ve.HeightRequest >= 0)
			return new Size(width, Math.Min(ve.HeightRequest, heightConstraint));

		// With unbounded height (e.g. inside a StackLayout) there is nothing to scroll within, so
		// like the other platforms the view asks for its content's height.
		_measuredUnbounded = double.IsPositiveInfinity(heightConstraint);
		if (_measuredUnbounded && _listView != null)
		{
			_listView.Measure(Gtk.Orientation.Vertical, Math.Max((int)width, 1), out _, out var natural, out _, out _);
			return new Size(width, Math.Max(natural, 1));
		}

		// Scrollable views report a small desired height so they don't
		// inflate their parent. The parent layout (Grid star row, Fill
		// alignment, etc.) drives the actual size via PlatformArrange.
		return new Size(width, Math.Max(1, Math.Min(50, heightConstraint)));
	}

	// Rows size themselves after they are realized; a view measured to its content has to
	// measure again once they have.
	void QueueUnboundedRemeasure()
	{
		if (!_measuredUnbounded || _invalidateQueued)
			return;
		_invalidateQueued = true;
		var generation = LayoutGeneration;
		GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
		{
			_invalidateQueued = false;
			if (generation == LayoutGeneration && VirtualView is IView view)
				view.InvalidateMeasure();
			return false;
		});
	}

	void HookSelectionChanged()
	{
		if (_selectionModel == null)
			return;

		_selectionModel.OnSelectionChanged += OnSelectionChanged;
	}

	void UnhookSelectionChanged()
	{
		if (_selectionModel == null)
			return;

		_selectionModel.OnSelectionChanged -= OnSelectionChanged;
	}

	void OnSelectionChanged(Gtk.SelectionModel sender, Gtk.SelectionModel.SelectionChangedSignalArgs args)
	{
		if (_updatingSelection || VirtualView is not CollectionView collectionView)
			return;

		try
		{
			_updatingSelection = true;
			switch (collectionView.SelectionMode)
			{
				case SelectionMode.None:
					collectionView.SelectedItem = null;
					collectionView.SelectedItems = [];
					break;
				case SelectionMode.Single:
					if (_selectionModel is Gtk.SingleSelection single)
					{
						var idx = (int)single.GetSelected();
						collectionView.SelectedItem = DataItemAt(idx);
						collectionView.SelectedItems = collectionView.SelectedItem != null
							? [collectionView.SelectedItem]
							: [];
					}
					break;
				case SelectionMode.Multiple:
					if (_selectionModel is Gtk.MultiSelection multi)
					{
						var selected = new List<object>();
						var set = multi.GetSelection();
						var count = (uint)set.GetSize();
						for (uint i = 0; i < count; i++)
						{
							var idx = (int)set.GetNth(i);
							if (DataItemAt(idx) is { } selectedItem)
								selected.Add(selectedItem);
						}

						collectionView.SelectedItems = selected;
						collectionView.SelectedItem = selected.Count > 0 ? selected[0] : null;
					}
					break;
			}
		}
		finally
		{
			_updatingSelection = false;
		}
		UpdateSelectionVisuals(collectionView);
	}

	public static void MapItemsSource(CollectionViewController handler, IView view)
	{
		if (view is not CollectionView collectionView)
			return;

		handler._dataRows.Clear();
		if (collectionView.ItemsSource != null)
		{
			if (collectionView.IsGrouped)
			{
				foreach (var group in collectionView.ItemsSource)
				{
					handler._dataRows.Add((group, RowKind.GroupHeader, group?.ToString() ?? "Group"));
					if (group is IEnumerable groupItems)
					{
						foreach (var item in groupItems)
							handler._dataRows.Add((item, RowKind.Item, item?.ToString() ?? string.Empty));
					}
					// Like the other platforms, a group only gets a footer row from a GroupFooterTemplate.
					if (collectionView.GroupFooterTemplate != null)
						handler._dataRows.Add((group, RowKind.GroupFooter, string.Empty));
				}
			}
			else
			{
				foreach (var item in collectionView.ItemsSource)
					handler._dataRows.Add((item, RowKind.Item, item?.ToString() ?? string.Empty));
			}
		}

		handler.PopulateRows(collectionView);

		// Subscribe to INotifyCollectionChanged for live updates
		handler.UnhookCollectionChanged();
		if (collectionView.ItemsSource is INotifyCollectionChanged incc)
		{
			handler._observedCollection = incc;
			incc.CollectionChanged += handler.OnCollectionChanged;
		}
	}

	void PopulateRows(CollectionView collectionView)
	{
		_items.Clear();
		_groupHeaderIndices.Clear();
		_rowOfDataRow.Clear();
		_specialRowState = GetSpecialRowState(collectionView);
		UpdateSpecialView(collectionView, HeaderRow);
		UpdateSpecialView(collectionView, FooterRow);
		UpdateSpecialView(collectionView, EmptyRow);

		// Collect all string representations first, then create StringList in one shot
		var strings = new List<string>();

		if (HasContent(collectionView.Header, collectionView.HeaderTemplate))
		{
			_items.Add(HeaderRow);
			strings.Add(string.Empty);
		}

		var span = GridSpan(collectionView);
		var cells = new List<object?>(span);
		void FlushCells()
		{
			if (cells.Count == 0)
				return;
			_items.Add(new GridRow(cells.ToArray()));
			strings.Add(string.Empty);
			cells.Clear();
		}

		foreach (var (item, kind, text) in _dataRows)
		{
			if (kind == RowKind.Item && span > 1)
			{
				if (cells.Count == span)
					FlushCells();
				_rowOfDataRow.Add(_items.Count);
				cells.Add(item);
				continue;
			}

			FlushCells();
			if (kind == RowKind.GroupHeader)
				_groupHeaderIndices.Add(_items.Count);
			_rowOfDataRow.Add(_items.Count);
			_items.Add(kind == RowKind.GroupFooter ? new GroupFooterRow(item) : item);
			strings.Add(text);
		}
		FlushCells();

		if (_dataRows.Count == 0 && HasContent(collectionView.EmptyView, collectionView.EmptyViewTemplate))
		{
			_items.Add(EmptyRow);
			strings.Add(collectionView.EmptyView is View ? string.Empty : collectionView.EmptyView?.ToString() ?? string.Empty);
		}

		if (HasContent(collectionView.Footer, collectionView.FooterTemplate))
		{
			_items.Add(FooterRow);
			strings.Add(string.Empty);
		}

		// Replace model in one shot — avoids O(n) individual Append/Remove signals
		UnhookSelectionChanged();
		_model = Gtk.StringList.New(strings.ToArray());
		_selectionModel = CreateSelectionModel(SelectionModeFor(collectionView), _model);
		_listView?.SetModel(_selectionModel);
		HookSelectionChanged();

		MapSelectedItem(this, collectionView);
		QueueUnboundedRemeasure();
	}

	// Grid cells share a list row, so the cells handle selection themselves rather than GTK's row selection.
	static SelectionMode SelectionModeFor(CollectionView collectionView) =>
		GridSpan(collectionView) > 1 ? SelectionMode.None : collectionView.SelectionMode;

	static Gtk.SelectionModel CreateSelectionModel(SelectionMode mode, Gtk.StringList model)
	{
		switch (mode)
		{
			case SelectionMode.Single:
				// GTK selects the first row by default, which would select the header or a data
				// item the app never selected.
				var single = Gtk.SingleSelection.New(model);
				single.SetAutoselect(false);
				single.SetCanUnselect(true);
				return single;
			case SelectionMode.Multiple:
				return Gtk.MultiSelection.New(model);
			default:
				return Gtk.NoSelection.New(model);
		}
	}

	void UnhookCollectionChanged()
	{
		if (_observedCollection != null)
		{
			_observedCollection.CollectionChanged -= OnCollectionChanged;
			_observedCollection = null;
		}
	}

	void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (VirtualView is not CollectionView collectionView)
			return;

		// For simplicity and correctness with grouped/template scenarios,
		// do a full reload on any change. The batch StringList.New() makes this fast.
		MapItemsSource(this, collectionView);
	}

	public static void MapSelectionMode(CollectionViewController handler, IView view)
	{
		if (view is not CollectionView collectionView || handler._model == null || handler._listView == null)
			return;

		handler.UnhookSelectionChanged();
		handler._selectionModel = CreateSelectionModel(SelectionModeFor(collectionView), handler._model);
		handler._listView.SetModel(handler._selectionModel);
		handler.HookSelectionChanged();
		MapSelectedItem(handler, view);
	}

	public static void MapSelectedItem(CollectionViewController handler, IView view)
	{
		if (view is not CollectionView collectionView || handler._selectionModel == null)
			return;

		try
		{
			handler._updatingSelection = true;
			handler.UpdateSelectionVisuals(collectionView);
			if (SelectionModeFor(collectionView) == SelectionMode.None)
			{
				handler._selectionModel.UnselectAll();
				return;
			}

			if (collectionView.SelectionMode == SelectionMode.Single && handler._selectionModel is Gtk.SingleSelection single)
			{
				var selectedIndex = collectionView.SelectedItem != null
					? handler.RowIndexOf(collectionView.SelectedItem)
					: -1;
				single.SetSelected(selectedIndex >= 0 ? (uint)selectedIndex : uint.MaxValue);
			}

			if (collectionView.SelectionMode == SelectionMode.Multiple && handler._selectionModel is Gtk.MultiSelection multi)
			{
				multi.UnselectAll();
				var selectedItems = collectionView.SelectedItems;
				if (selectedItems == null)
					return;

				foreach (var selected in selectedItems)
				{
					var idx = handler.RowIndexOf(selected);
					if (idx >= 0)
						multi.SelectItem((uint)idx, true);
				}
			}
		}
		finally
		{
			handler._updatingSelection = false;
		}
	}

	public static void MapSelectedItems(CollectionViewController handler, IView view)
	{
		MapSelectedItem(handler, view);
	}

	public static void MapEmptyView(CollectionViewController handler, IView view)
	{
		if (view is not CollectionView collectionView)
			return;
		handler.ReloadRows(collectionView);
	}

	public static void MapScrollBarVisibility(CollectionViewController handler, IView view)
	{
		if (view is not CollectionView collectionView || handler.PlatformView == null)
			return;

		var h = collectionView.HorizontalScrollBarVisibility switch
		{
			ScrollBarVisibility.Always => Gtk.PolicyType.Always,
			ScrollBarVisibility.Never => Gtk.PolicyType.Never,
			_ => Gtk.PolicyType.Automatic,
		};
		var v = collectionView.VerticalScrollBarVisibility switch
		{
			ScrollBarVisibility.Always => Gtk.PolicyType.Always,
			ScrollBarVisibility.Never => Gtk.PolicyType.Never,
			_ => Gtk.PolicyType.Automatic,
		};
		handler.PlatformView.SetPolicy(h, v);
	}

	public static void MapHeader(CollectionViewController handler, IView view)
	{
		if (view is not CollectionView collectionView)
			return;
		handler.ReloadRows(collectionView);
	}

	public static void MapFooter(CollectionViewController handler, IView view)
	{
		if (view is not CollectionView collectionView)
			return;
		handler.ReloadRows(collectionView);
	}

	public static void MapItemsLayout(CollectionViewController handler, IView view)
	{
		if (view is not CollectionView collectionView || handler._listView == null)
			return;

		handler.ObserveItemsLayout(collectionView.ItemsLayout);
		handler.ApplyItemsLayout(collectionView);
		// Span decides how items are grouped into rows, and a grid needs the templated rows.
		handler.ReloadRows(collectionView, force: true);
	}

	void ApplyItemsLayout(CollectionView collectionView)
	{
		if (_listView == null)
			return;

		var horizontal = IsHorizontal;
		_listView.SetOrientation(horizontal ? Gtk.Orientation.Horizontal : Gtk.Orientation.Vertical);

		// The spacing between rows is a margin on each row but the last; the spacing between
		// cells within a grid row is the row box's spacing.
		var spacing = collectionView.ItemsLayout switch
		{
			LinearItemsLayout linear => linear.ItemSpacing,
			GridItemsLayout grid => horizontal ? grid.HorizontalItemSpacing : grid.VerticalItemSpacing,
			_ => 0,
		};
		// A widget's own style provider doesn't reach its rows, so this list's rows are matched by
		// a class only this list carries.
		RemoveSpacingProvider();
		_listView.AddCssClass(_spacingCssClass);
		if (spacing > 0 && Gdk.Display.GetDefault() is { } display)
		{
			_spacingProvider = Gtk.CssProvider.New();
			_spacingProvider.LoadFromString(
				$"listview.{_spacingCssClass} > row:not(:last-child) {{ margin-{(horizontal ? "right" : "bottom")}: {(int)Math.Round(spacing)}px; }}");
			Gtk.StyleContext.AddProviderForDisplay(display, _spacingProvider, Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION);
		}
	}

	void RemoveSpacingProvider()
	{
		if (_spacingProvider != null && Gdk.Display.GetDefault() is { } display)
			Gtk.StyleContext.RemoveProviderForDisplay(display, _spacingProvider);
		_spacingProvider = null;
	}

	void ObserveItemsLayout(IItemsLayout? layout)
	{
		if (ReferenceEquals(_observedLayout, layout))
			return;
		_layoutProxy?.Unsubscribe();
		_observedLayout = layout;
		if (layout is INotifyPropertyChanged notify)
		{
			_layoutChanged ??= OnItemsLayoutPropertyChanged;
			_layoutProxy ??= new WeakNotifyPropertyChangedProxy();
			_layoutProxy.Subscribe(notify, _layoutChanged);
		}
	}

	void OnItemsLayoutPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (VirtualView is not CollectionView collectionView || !ReferenceEquals(sender, collectionView.ItemsLayout))
			return;
		ApplyItemsLayout(collectionView);
		if (e.PropertyName == GridItemsLayout.SpanProperty.PropertyName
			|| e.PropertyName == GridItemsLayout.HorizontalItemSpacingProperty.PropertyName
			|| e.PropertyName == GridItemsLayout.VerticalItemSpacingProperty.PropertyName)
			ReloadRows(collectionView, force: true);
	}

	public static void MapItemTemplate(CollectionViewController handler, IView view)
	{
		// Rebuild the ListView with the appropriate factory (string vs template)
		handler.RebuildListView();
		if (view is CollectionView collectionView)
			handler.ApplyItemsLayout(collectionView);
		MapAccessibility(handler, view);
	}

	public static void MapItemSizingStrategy(CollectionViewController handler, IView view) { }
	public static void MapItemsUpdatingScrollMode(CollectionViewController handler, IView view) { }
	public static void MapIsGrouped(CollectionViewController handler, IView view)
	{
		// Grouping affects how ItemsSource is flattened — re-map items
		MapItemsSource(handler, view);
	}
	public static void MapCanReorderItems(CollectionViewController handler, IView view) { }
	public static void MapAccessibility(CollectionViewController handler, IView view)
	{
		if (handler.PlatformView is null || handler._listView is null || view is not BindableObject bindable)
			return;

		var excluded = AutomationProperties.GetExcludedWithChildren(bindable);
		var inAccessibleTree = AutomationProperties.GetIsInAccessibleTree(bindable);
		var role = excluded == true || inAccessibleTree == false
			? Gtk.AccessibleRole.None
			: Gtk.AccessibleRole.List;

		if (view is CollectionView collectionView)
		{
			var description = SemanticProperties.GetDescription(collectionView);
			var hint = SemanticProperties.GetHint(collectionView);
			var isHeading = SemanticProperties.GetHeadingLevel(collectionView) != SemanticHeadingLevel.None;
			foreach (var widget in new Gtk.Widget[] { handler.PlatformView, handler._listView })
			{
				widget.SetAccessibleDescriptionAndHint(description, hint);
				widget.SetHeading(false);
				widget.AccessibleRole = role == Gtk.AccessibleRole.None
					? role
					: isHeading ? Gtk.AccessibleRole.Heading : role;
			}
		}
	}
}
