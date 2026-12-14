#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.Handlers.Compatibility
{
	/// <summary>
	/// Linux renderer for the obsolete <see cref="ListView"/>. Cells are realized from the
	/// list's templated items into a vertical GTK box inside a scrolled window; rows are not virtualized.
	/// Desktop GTK has no pull gesture, so pull-to-refresh is offered, like the Linux RefreshView, as a
	/// refresh button above the rows (also F5 or Ctrl+R) with a spinner while the list is refreshing.
	/// Cell context actions open as a popover on secondary click or touch long press.
	/// </summary>
	[Obsolete("ListView is deprecated. Please use CollectionView instead.")]
	public class ListViewRenderer : ViewHandler<ListView, Gtk.ScrolledWindow>
	{
		public static IPropertyMapper<ListView, ListViewRenderer> Mapper = new PropertyMapper<ListView, ListViewRenderer>(ViewMapper)
		{
			[nameof(ListView.HeaderElement)] = MapHeader,
			[nameof(ListView.FooterElement)] = MapFooter,
			[ListView.SelectedItemProperty.PropertyName] = MapSelectedItem,
			[ListView.SeparatorVisibilityProperty.PropertyName] = MapRows,
			[ListView.SeparatorColorProperty.PropertyName] = MapRows,
			[ListView.RowHeightProperty.PropertyName] = MapRows,
			[ListView.HasUnevenRowsProperty.PropertyName] = MapRows,
			[ListView.IsGroupingEnabledProperty.PropertyName] = MapRows,
			[ListView.VerticalScrollBarVisibilityProperty.PropertyName] = MapScrollBarVisibility,
			[ListView.HorizontalScrollBarVisibilityProperty.PropertyName] = MapScrollBarVisibility,
			[ListView.IsPullToRefreshEnabledProperty.PropertyName] = MapRefresh,
			[ListView.IsRefreshingProperty.PropertyName] = MapRefresh,
			[nameof(ListView.RefreshAllowed)] = MapRefresh,
			[ListView.RefreshControlColorProperty.PropertyName] = MapRefresh,
		};

		public static CommandMapper<ListView, ListViewRenderer> CommandMapper = new(ViewCommandMapper);

		static readonly Color DefaultSelectionColor = Color.FromRgba(0x35, 0x84, 0xe4, 0x40);

		readonly List<CellRow> _rows = [];
		readonly List<(Gtk.Widget Widget, Cell Cell)> _selectable = [];
		Gtk.Widget? _tappedRow;
		Gtk.Box? _outer;
		Gtk.Box? _list;
		Gtk.Box? _refreshBar;
		Gtk.Spinner? _refreshSpinner;
		Gtk.Button? _refreshButton;
		Gtk.EventControllerKey? _keyController;
		Gtk.Popover? _contextMenu;
		Gtk.Widget? _header;
		Gtk.Widget? _footer;
		CellRow? _headerHost;
		CellRow? _footerHost;
		bool _rebuildQueued;

		public ListViewRenderer() : base(Mapper, CommandMapper)
		{
		}

		public ListViewRenderer(IPropertyMapper? mapper) : base(mapper ?? Mapper, CommandMapper)
		{
		}

		protected override Gtk.ScrolledWindow CreatePlatformView()
		{
			var scrolled = Gtk.ScrolledWindow.New();
			scrolled.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
			_outer = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			_list = Gtk.Box.New(Gtk.Orientation.Vertical, 0);

			_refreshBar = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
			_refreshBar.SetHalign(Gtk.Align.Center);
			_refreshBar.SetMarginTop(4);
			_refreshBar.SetMarginBottom(4);
			_refreshBar.SetVisible(false);
			_refreshSpinner = Gtk.Spinner.New();
			_refreshSpinner.SetVisible(false);
			_refreshBar.Append(_refreshSpinner);
			_refreshButton = Gtk.Button.NewFromIconName("view-refresh-symbolic");
			_refreshButton.AddCssClass("flat");
			_refreshButton.SetTooltipText("Refresh (F5)");
			_refreshButton.SetAccessibleText(Gtk.AccessibleProperty.Label, "Refresh");
			_refreshBar.Append(_refreshButton);

			_outer.Append(_refreshBar);
			_outer.Append(_list);
			scrolled.SetChild(_outer);
			return scrolled;
		}

		protected override void ConnectHandler(Gtk.ScrolledWindow platformView)
		{
			base.ConnectHandler(platformView);
			var templatedItems = ((ITemplatedItemsView<Cell>)VirtualView).TemplatedItems;
			templatedItems.CollectionChanged += OnCollectionChanged;
			templatedItems.GroupedCollectionChanged += OnCollectionChanged;
			VirtualView.ScrollToRequested += OnScrollToRequested;
			if (_refreshButton is not null)
				_refreshButton.OnClicked += OnRefreshClicked;
			_keyController = Gtk.EventControllerKey.New();
			_keyController.OnKeyPressed += OnKeyPressed;
			platformView.AddController(_keyController);
			Rebuild();
		}

		protected override void DisconnectHandler(Gtk.ScrolledWindow platformView)
		{
			var templatedItems = ((ITemplatedItemsView<Cell>)VirtualView).TemplatedItems;
			templatedItems.CollectionChanged -= OnCollectionChanged;
			templatedItems.GroupedCollectionChanged -= OnCollectionChanged;
			VirtualView.ScrollToRequested -= OnScrollToRequested;
			if (_refreshButton is not null)
				_refreshButton.OnClicked -= OnRefreshClicked;
			if (_keyController is not null)
			{
				_keyController.OnKeyPressed -= OnKeyPressed;
				platformView.RemoveController(_keyController);
				_keyController = null;
			}
			_refreshSpinner?.Stop();
			ClearRows();
			_headerHost?.Dispose();
			_footerHost?.Dispose();
			_headerHost = _footerHost = null;
			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			var size = base.GetDesiredSize(widthConstraint, heightConstraint);
			if (!double.IsInfinity(heightConstraint) && VirtualView.VerticalOptions.Alignment == LayoutAlignment.Fill)
				size.Height = heightConstraint;
			if (!double.IsInfinity(widthConstraint))
				size.Width = widthConstraint;
			return size;
		}

		void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => QueueRebuild();

		void QueueRebuild()
		{
			if (_rebuildQueued)
				return;
			_rebuildQueued = true;
			GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, () =>
			{
				_rebuildQueued = false;
				if (VirtualView is not null && PlatformView is not null)
					Rebuild();
				return false;
			});
		}

		void ClearRows()
		{
			CloseContextMenu();
			foreach (var row in _rows)
				row.Dispose();
			_rows.Clear();
			_selectable.Clear();
			_tappedRow = null;
			if (_list is null)
				return;
			while (_list.GetFirstChild() is Gtk.Widget child)
				_list.Remove(child);
		}

		void Rebuild()
		{
			if (_list is null || MauiContext is null || VirtualView is null)
				return;

			ClearRows();
			var listView = VirtualView;
			var templatedItems = ((ITemplatedItemsView<Cell>)listView).TemplatedItems;

			if (listView.IsGroupingEnabled)
			{
				for (var g = 0; g < templatedItems.Count; g++)
				{
					var group = templatedItems.GetGroup(g);
					if (group.HeaderContent is Cell headerCell)
						AppendRow(headerCell, g, -1, groupHeader: true);
					for (var i = 0; i < group.Count; i++)
						AppendRow(group[i], g, i, groupHeader: false);
				}
			}
			else
			{
				for (var i = 0; i < templatedItems.Count; i++)
					AppendRow(templatedItems[i], 0, i, groupHeader: false);
			}

			UpdateSelection();
		}

		void AppendRow(Cell cell, int group, int index, bool groupHeader)
		{
			var listView = VirtualView;
			var row = CellRow.Create(cell, MauiContext!, () => listView.HasUnevenRows ? -1 : listView.RowHeight);
			_rows.Add(row);
			_list!.Append(row.Widget);

			if (groupHeader)
			{
				row.Widget.AddCssClass("heading");
			}
			else
			{
				_selectable.Add((row.Widget, cell));
				var click = Gtk.GestureClick.New();
				var widget = row.Widget;
				click.OnReleased += (_, _) => OnRowTapped(widget, cell, group, index);
				row.Widget.AddController(click);
				AttachContextActions(row.Widget, cell);
			}

			if (listView.SeparatorVisibility == SeparatorVisibility.Default)
			{
				var separator = Gtk.Separator.New(Gtk.Orientation.Horizontal);
				separator.UpdateCss(listView.SeparatorColor is { } color ? $"background: {color.ToCssColor()};" : null, "SeparatorColor");
				_list.Append(separator);
			}
		}

		void AttachContextActions(Gtk.Widget widget, Cell cell)
		{
			var secondary = Gtk.GestureClick.New();
			secondary.SetButton(3);
			secondary.OnPressed += (gesture, args) =>
			{
				if (ShowContextActions(widget, cell, args.X, args.Y))
					gesture.SetState(Gtk.EventSequenceState.Claimed);
			};
			widget.AddController(secondary);

			var longPress = Gtk.GestureLongPress.New();
			longPress.SetTouchOnly(true);
			longPress.OnPressed += (gesture, args) =>
			{
				if (ShowContextActions(widget, cell, args.X, args.Y))
					gesture.SetState(Gtk.EventSequenceState.Claimed);
			};
			widget.AddController(longPress);
		}

		bool ShowContextActions(Gtk.Widget widget, Cell cell, double x, double y)
		{
			if (!cell.HasContextActions || !cell.IsEnabled || VirtualView is not { IsEnabled: true })
				return false;

			CloseContextMenu();
			var box = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			foreach (var item in cell.ContextActions)
			{
				var button = Gtk.Button.NewWithLabel(item.Text ?? string.Empty);
				button.AddCssClass("flat");
				if (item.IsDestructive)
					button.AddCssClass("destructive-action");
				button.SetSensitive(item.IsEnabled);
				var menuItem = item;
				button.OnClicked += (_, _) =>
				{
					CloseContextMenu();
					((IMenuItemController)menuItem).Activate();
				};
				box.Append(button);
			}

			var popover = Gtk.Popover.New();
			popover.SetChild(box);
			popover.SetHasArrow(false);
			popover.SetParent(widget);
			popover.SetPointingTo(new Gdk.Rectangle { X = (int)x, Y = (int)y, Width = 1, Height = 1 });
			popover.OnClosed += (_, _) =>
			{
				if (_contextMenu == popover)
					_contextMenu = null;
				// Unparent after the close signal finishes; GTK is still dispatching on the popover.
				GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, () =>
				{
					if (popover.GetParent() is not null)
						popover.Unparent();
					return false;
				});
			};
			_contextMenu = popover;
			popover.Popup();
			return true;
		}

		void CloseContextMenu()
		{
			if (_contextMenu is not { } popover)
				return;
			_contextMenu = null;
			popover.Popdown();
			if (popover.GetParent() is not null)
				popover.Unparent();
		}

		internal IReadOnlyList<(Gtk.Widget Widget, Cell Cell)> SelectableRows => _selectable;

		internal void OnRowTapped(Gtk.Widget widget, Cell cell, int group, int index)
		{
			if (VirtualView is not { } lv || !cell.IsEnabled)
				return;
			_tappedRow = widget;
			if (lv.IsGroupingEnabled)
				lv.NotifyRowTapped(group, index, cell);
			else
				lv.NotifyRowTapped(index, cell);
			// Equal items leave SelectedItem unchanged, so the highlight must still move to the tapped row.
			UpdateSelection();
		}

		void UpdateSelection()
		{
			var selected = VirtualView?.SelectedItem;
			Gtk.Widget? selectedRow = null;
			if (selected is not null)
			{
				// Highlight one row like the other platforms: the tapped row, else the first matching item.
				foreach (var (widget, cell) in _selectable)
				{
					if (!Equals(cell.BindingContext, selected))
						continue;
					if (widget == _tappedRow)
					{
						selectedRow = widget;
						break;
					}
					selectedRow ??= widget;
				}
			}

			foreach (var (widget, _) in _selectable)
				widget.UpdateCss(widget == selectedRow ? $"background: {DefaultSelectionColor.ToCssColor()};" : null, "Selection");
		}

		void OnScrollToRequested(object? sender, ScrollToRequestedEventArgs e)
		{
			if (PlatformView is null || _outer is null)
				return;
			var item = ((ITemplatedItemsListScrollToRequestedEventArgs)e).Item;
			foreach (var (widget, cell) in _selectable)
			{
				if (!Equals(cell.BindingContext, item))
					continue;
				if (widget.ComputeBounds(_outer, out var bounds))
				{
					var adjustment = PlatformView.GetVadjustment();
					var page = adjustment.GetPageSize();
					var y = e.Position switch
					{
						ScrollToPosition.End => bounds.GetY() + bounds.GetHeight() - page,
						ScrollToPosition.Center => bounds.GetY() + (bounds.GetHeight() - page) / 2,
						_ => bounds.GetY(),
					};
					adjustment.SetValue(Math.Clamp(y, adjustment.GetLower(), Math.Max(adjustment.GetLower(), adjustment.GetUpper() - page)));
				}
				return;
			}
		}

		void UpdateHeaderFooter(ref Gtk.Widget? widget, ref CellRow? host, Element? element, bool header)
		{
			if (_outer is null || MauiContext is null)
				return;

			host?.Dispose();
			host = null;
			if (widget is not null)
				_outer.Remove(widget);
			widget = null;

			if (element is not View view)
				return;

			host = CellRow.CreateForView(view, MauiContext);
			widget = host.Widget;
			if (header)
				_outer.InsertChildAfter(widget, _refreshBar);
			else
				_outer.Append(widget);
		}

		public static void MapHeader(ListViewRenderer handler, ListView listView) =>
			handler.UpdateHeaderFooter(ref handler._header, ref handler._headerHost, listView.HeaderElement, header: true);

		public static void MapFooter(ListViewRenderer handler, ListView listView) =>
			handler.UpdateHeaderFooter(ref handler._footer, ref handler._footerHost, listView.FooterElement, header: false);

		void OnRefreshClicked(Gtk.Button sender, EventArgs args) => RequestRefresh();

		bool OnKeyPressed(Gtk.EventControllerKey sender, Gtk.EventControllerKey.KeyPressedSignalArgs args)
		{
			var isRefreshKey = args.Keyval == Gdk.Constants.KEY_F5 ||
				(args.Keyval is Gdk.Constants.KEY_r or Gdk.Constants.KEY_R && args.State.HasFlag(Gdk.ModifierType.ControlMask));
			if (!isRefreshKey || !CanRequestRefresh())
				return false;
			RequestRefresh();
			return true;
		}

		bool CanRequestRefresh() =>
			VirtualView is { IsPullToRefreshEnabled: true, RefreshAllowed: true };

		void RequestRefresh()
		{
			if (CanRequestRefresh() && VirtualView.IsEnabled && !VirtualView.IsRefreshing)
				((IListViewController)VirtualView).SendRefreshing();
		}

		void UpdateRefresh()
		{
			if (VirtualView is not { } listView || _refreshBar is null || _refreshSpinner is null || _refreshButton is null)
				return;

			var canRefresh = CanRequestRefresh();
			var isRefreshing = listView.IsRefreshing;
			_refreshButton.SetVisible(canRefresh);
			_refreshSpinner.SetVisible(isRefreshing);
			_refreshSpinner.SetSpinning(isRefreshing);
			_refreshBar.SetVisible(canRefresh || isRefreshing);
			var color = listView.RefreshControlColor;
			var css = color is null ? null : $"color: {color.ToCssColor()};";
			_refreshSpinner.UpdateCss(css, "RefreshColor");
			_refreshButton.UpdateCss(css, "RefreshColor");
		}

		internal static void MapRefresh(ListViewRenderer handler, ListView listView) => handler.UpdateRefresh();

		public static void MapSelectedItem(ListViewRenderer handler, ListView listView) => handler.UpdateSelection();

		public static void MapRows(ListViewRenderer handler, ListView listView) => handler.QueueRebuild();

		public static void MapScrollBarVisibility(ListViewRenderer handler, ListView listView)
		{
			handler.PlatformView?.SetPolicy(
				listView.HorizontalScrollBarVisibility == ScrollBarVisibility.Never ? Gtk.PolicyType.Never : Gtk.PolicyType.Automatic,
				listView.VerticalScrollBarVisibility switch
				{
					ScrollBarVisibility.Never => Gtk.PolicyType.External,
					ScrollBarVisibility.Always => Gtk.PolicyType.Always,
					_ => Gtk.PolicyType.Automatic,
				});
		}
	}
}
