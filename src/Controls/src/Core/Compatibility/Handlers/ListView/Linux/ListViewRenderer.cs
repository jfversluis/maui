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
		};

		public static CommandMapper<ListView, ListViewRenderer> CommandMapper = new(ViewCommandMapper);

		static readonly Color DefaultSelectionColor = Color.FromRgba(0x35, 0x84, 0xe4, 0x40);

		readonly List<CellRow> _rows = [];
		readonly List<(Gtk.Widget Widget, Cell Cell)> _selectable = [];
		Gtk.Box? _outer;
		Gtk.Box? _list;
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
			Rebuild();
		}

		protected override void DisconnectHandler(Gtk.ScrolledWindow platformView)
		{
			var templatedItems = ((ITemplatedItemsView<Cell>)VirtualView).TemplatedItems;
			templatedItems.CollectionChanged -= OnCollectionChanged;
			templatedItems.GroupedCollectionChanged -= OnCollectionChanged;
			VirtualView.ScrollToRequested -= OnScrollToRequested;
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
			foreach (var row in _rows)
				row.Dispose();
			_rows.Clear();
			_selectable.Clear();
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
				click.OnReleased += (_, _) =>
				{
					if (VirtualView is not { } lv || !cell.IsEnabled)
						return;
					if (lv.IsGroupingEnabled)
						lv.NotifyRowTapped(group, index, cell);
					else
						lv.NotifyRowTapped(index, cell);
				};
				row.Widget.AddController(click);
			}

			if (listView.SeparatorVisibility == SeparatorVisibility.Default)
			{
				var separator = Gtk.Separator.New(Gtk.Orientation.Horizontal);
				separator.UpdateCss(listView.SeparatorColor is { } color ? $"background: {color.ToCssColor()};" : null, "SeparatorColor");
				_list.Append(separator);
			}
		}

		void UpdateSelection()
		{
			var selected = VirtualView?.SelectedItem;
			foreach (var (widget, cell) in _selectable)
			{
				var isSelected = selected is not null && Equals(cell.BindingContext, selected);
				widget.UpdateCss(isSelected ? $"background: {DefaultSelectionColor.ToCssColor()};" : null, "Selection");
			}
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
				_outer.Prepend(widget);
			else
				_outer.Append(widget);
		}

		public static void MapHeader(ListViewRenderer handler, ListView listView) =>
			handler.UpdateHeaderFooter(ref handler._header, ref handler._headerHost, listView.HeaderElement, header: true);

		public static void MapFooter(ListViewRenderer handler, ListView listView) =>
			handler.UpdateHeaderFooter(ref handler._footer, ref handler._footerHost, listView.FooterElement, header: false);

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
