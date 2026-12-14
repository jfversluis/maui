#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.Handlers.Compatibility
{
	/// <summary>
	/// Linux renderer for the obsolete <see cref="TableView"/>. Sections and cells from the table
	/// model are realized into a vertical GTK box inside a scrolled window.
	/// </summary>
	[Obsolete("TableView is deprecated. Please use CollectionView instead.")]
	public class TableViewRenderer : ViewHandler<TableView, Gtk.ScrolledWindow>
	{
		public static IPropertyMapper<TableView, TableViewRenderer> Mapper = new PropertyMapper<TableView, TableViewRenderer>(ViewMapper)
		{
			[TableView.RowHeightProperty.PropertyName] = MapRows,
			[TableView.HasUnevenRowsProperty.PropertyName] = MapRows,
			[nameof(TableView.Intent)] = MapRows,
		};

		public static CommandMapper<TableView, TableViewRenderer> CommandMapper = new(ViewCommandMapper);

		readonly List<CellRow> _rows = [];
		Gtk.Box? _content;
		bool _rebuildQueued;

		public TableViewRenderer() : base(Mapper, CommandMapper)
		{
		}

		public TableViewRenderer(IPropertyMapper? mapper) : base(mapper ?? Mapper, CommandMapper)
		{
		}

		protected override Gtk.ScrolledWindow CreatePlatformView()
		{
			var scrolled = Gtk.ScrolledWindow.New();
			scrolled.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
			_content = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			scrolled.SetChild(_content);
			return scrolled;
		}

		protected override void ConnectHandler(Gtk.ScrolledWindow platformView)
		{
			base.ConnectHandler(platformView);
			VirtualView.ModelChanged += OnModelChanged;
			Rebuild();
		}

		protected override void DisconnectHandler(Gtk.ScrolledWindow platformView)
		{
			VirtualView.ModelChanged -= OnModelChanged;
			ClearRows();
			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			var size = base.GetDesiredSize(widthConstraint, heightConstraint);
			// Like Android, an unbounded height (e.g. in a VerticalStackLayout) sizes the table to all of its rows.
			if (double.IsInfinity(heightConstraint) && _content is not null && !Primitives.Dimension.IsExplicitSet(((IView)VirtualView).Height))
			{
				var width = double.IsInfinity(widthConstraint) ? -1 : (int)Math.Max(0, widthConstraint);
				_content.Measure(Gtk.Orientation.Vertical, width, out _, out var natural, out _, out _);
				size.Height = Math.Max(size.Height, natural);
			}
			if (!double.IsInfinity(heightConstraint) && VirtualView.VerticalOptions.Alignment == LayoutAlignment.Fill)
				size.Height = heightConstraint;
			if (!double.IsInfinity(widthConstraint))
				size.Width = widthConstraint;
			return size;
		}

		void OnModelChanged(object? sender, EventArgs e) => QueueRebuild();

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
			if (_content is null)
				return;
			while (_content.GetFirstChild() is Gtk.Widget child)
				_content.Remove(child);
		}

		void Rebuild()
		{
			if (_content is null || MauiContext is null || VirtualView is null)
				return;

			ClearRows();
			var tableView = VirtualView;
			var model = ((ITableViewController)tableView).Model;

			for (var section = 0; section < model.GetSectionCount(); section++)
			{
				var title = model.GetSectionTitle(section);
				if (!string.IsNullOrEmpty(title))
				{
					var header = Gtk.Label.New(title);
					header.SetHalign(Gtk.Align.Start);
					header.SetMarginStart(12);
					header.SetMarginTop(section == 0 ? 8 : 16);
					header.SetMarginBottom(4);
					header.AddCssClass("heading");
					var color = model.GetSectionTextColor(section);
					header.UpdateCss(color is null ? null : $"color: {color.ToCssColor()};", "SectionTextColor");
					_content.Append(header);
				}

				for (var rowIndex = 0; rowIndex < model.GetRowCount(section); rowIndex++)
				{
					if (model.GetCell(section, rowIndex) is not Cell cell)
						continue;
					var row = CellRow.Create(cell, MauiContext, () => tableView.HasUnevenRows ? -1 : tableView.RowHeight);
					_rows.Add(row);
					var capturedSection = section;
					var capturedRow = rowIndex;
					var click = Gtk.GestureClick.New();
					click.OnReleased += (_, _) =>
					{
						if (cell.IsEnabled && VirtualView is { } tv)
							((ITableViewController)tv).Model.RowSelected(capturedSection, capturedRow);
					};
					row.Widget.AddController(click);
					_content.Append(row.Widget);
					_content.Append(Gtk.Separator.New(Gtk.Orientation.Horizontal));
				}
			}
		}

		public static void MapRows(TableViewRenderer handler, TableView tableView) => handler.QueueRebuild();
	}
}
