#nullable enable
using System;
using System.ComponentModel;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.Handlers.Compatibility
{
	/// <summary>
	/// Creates GTK rows for ListView and TableView cells. ViewCell content goes through the regular
	/// handler pipeline; the built-in text, image, switch and entry cells map to native GTK widgets.
	/// Dispose the returned row to detach property listeners and allocation observers.
	/// </summary>
#pragma warning disable CS0618 // Type or member is obsolete
	internal sealed class CellRow : IDisposable
	{
		const int MinimumRowHeight = 20;

		readonly Cell? _cell;
		readonly IMauiContext _mauiContext;
		readonly Func<double> _rowHeight;
		AllocationObserver? _observer;
		Gtk.Label? _text;
		Gtk.Label? _detail;
		Gtk.Picture? _image;
		Gtk.Switch? _switch;
		Gtk.Entry? _entry;
		View? _hostedView;
		bool _updating;
		bool _disposed;

		CellRow(Cell? cell, IMauiContext mauiContext, Func<double> rowHeight)
		{
			_cell = cell;
			_mauiContext = mauiContext;
			_rowHeight = rowHeight;
			Widget = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
			Widget.SetHexpand(true);
			Widget.AddCssClass("maui-cell");
		}

		public Gtk.Box Widget { get; }

		public static CellRow Create(Cell cell, IMauiContext mauiContext, Func<double> rowHeight)
		{
			var row = new CellRow(cell, mauiContext, rowHeight);
			row.Build();
			cell.PropertyChanged += row.OnCellPropertyChanged;
			return row;
		}

		/// <summary>Hosts a header or footer view that is not owned by a cell.</summary>
		public static CellRow CreateForView(View view, IMauiContext mauiContext)
		{
			var row = new CellRow(null, mauiContext, () => -1);
			row.BuildView(view);
			return row;
		}

		void Build()
		{
			switch (_cell)
			{
				case ViewCell { View: View view }:
					BuildView(view);
					break;
				case ViewCell:
					break;
				case SwitchCell switchCell:
					_text = CreateLabel();
					_text.SetHexpand(true);
					_switch = Gtk.Switch.New();
					_switch.SetValign(Gtk.Align.Center);
					_switch.SetMarginEnd(12);
					_switch.OnStateSet += (_, args) =>
					{
						if (!_updating)
							switchCell.On = args.State;
						return false;
					};
					Widget.Append(_text);
					Widget.Append(_switch);
					break;
				case EntryCell entryCell:
					_text = CreateLabel();
					_entry = Gtk.Entry.New();
					_entry.SetHexpand(true);
					_entry.SetValign(Gtk.Align.Center);
					_entry.SetMarginEnd(12);
					_entry.OnChanged += (_, _) =>
					{
						if (!_updating)
							entryCell.Text = _entry.GetText();
					};
					_entry.OnActivate += (_, _) => ((IEntryCellController)entryCell).SendCompleted();
					Widget.Append(_text);
					Widget.Append(_entry);
					break;
				case TextCell textCell:
					if (textCell is ImageCell)
					{
						_image = Gtk.Picture.New();
						_image.SetContentFit(Gtk.ContentFit.Contain);
						_image.SetSizeRequest(40, 40);
						_image.SetMarginStart(12);
						_image.SetValign(Gtk.Align.Center);
						Widget.Append(_image);
					}
					var stack = Gtk.Box.New(Gtk.Orientation.Vertical, 2);
					stack.SetHexpand(true);
					stack.SetValign(Gtk.Align.Center);
					_text = CreateLabel();
					_detail = CreateLabel();
					_detail.SetMarginTop(0);
					_detail.AddCssClass("dim-label");
					stack.Append(_text);
					stack.Append(_detail);
					Widget.Append(stack);
					break;
				default:
					_text = CreateLabel();
					Widget.Append(_text);
					break;
			}

			UpdateAll();
		}

		void BuildView(View view)
		{
			_hostedView = view;
			var native = (Gtk.Widget)view.ToPlatform(_mauiContext);
			LayoutPanel.MarkExternallyManaged(native);
			native.SetHexpand(true);
			native.SetVexpand(false);
			if (native.GetParent() is Gtk.Widget parent && parent != Widget)
				native.Unparent();
			Widget.Append(native);

			var initial = ((IView)view).Measure(400, double.PositiveInfinity);
			native.SetSizeRequest(-1, RowHeightFor(initial.Height));

			_observer = new AllocationObserver(native, (width, _) =>
			{
				if (_disposed)
					return;
				view.InvalidateMeasure();
				var measured = ((IView)view).Measure(width, double.PositiveInfinity);
				var height = RowHeightFor(measured.Height);
				((IView)view).Arrange(new Rect(0, 0, width, height));
				native.SetSizeRequest(-1, height);
			}, _mauiContext.CreateLogger<CellRow>());
		}

		int RowHeightFor(double measuredHeight)
		{
			var fixedHeight = _cell is { Height: > 0 } cell ? cell.Height : _rowHeight();
			var height = fixedHeight > 0 ? fixedHeight : measuredHeight;
			return Math.Max((int)Math.Ceiling(height), MinimumRowHeight);
		}

		static Gtk.Label CreateLabel()
		{
			var label = Gtk.Label.New(string.Empty);
			label.SetHalign(Gtk.Align.Start);
			label.SetXalign(0);
			label.SetWrap(true);
			label.SetMarginStart(12);
			label.SetMarginEnd(12);
			label.SetMarginTop(10);
			label.SetMarginBottom(10);
			return label;
		}

		void OnCellPropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			if (!_disposed)
				UpdateAll();
		}

		void UpdateAll()
		{
			if (_cell is null)
				return;
			_updating = true;
			try
			{
				Widget.SetSensitive(_cell.IsEnabled);
				switch (_cell)
				{
					case SwitchCell switchCell:
						SetText(_text, switchCell.Text, null);
						if (_switch is not null && _switch.GetActive() != switchCell.On)
							_switch.SetActive(switchCell.On);
						_switch?.UpdateCss(switchCell.OnColor is { } onColor ? $"switch:checked {{ background: {onColor.ToCssColor()}; }}" : null, "OnColor");
						break;
					case EntryCell entryCell:
						SetText(_text, entryCell.Label, entryCell.LabelColor);
						if (_entry is not null)
						{
							if (_entry.GetText() != (entryCell.Text ?? string.Empty))
								_entry.SetText(entryCell.Text ?? string.Empty);
							_entry.SetPlaceholderText(entryCell.Placeholder);
							_entry.SetAlignment(entryCell.HorizontalTextAlignment switch
							{
								TextAlignment.Center => 0.5f,
								TextAlignment.End => 1f,
								_ => 0f,
							});
						}
						break;
					case TextCell textCell:
						SetText(_text, textCell.Text, textCell.TextColor);
						SetText(_detail, textCell.Detail, textCell.DetailColor);
						if (_text is not null)
							_text.SetMarginBottom(string.IsNullOrEmpty(textCell.Detail) ? 10 : 0);
						if (textCell is ImageCell imageCell)
							UpdateImage(imageCell);
						break;
					case ViewCell:
						break;
					default:
						SetText(_text, _cell.ToString(), null);
						break;
				}
			}
			finally
			{
				_updating = false;
			}
		}

		static void SetText(Gtk.Label? label, string? text, Color? color)
		{
			if (label is null)
				return;
			label.SetText(text ?? string.Empty);
			label.SetVisible(!string.IsNullOrEmpty(text));
			label.UpdateCss(color is null ? null : $"color: {color.ToCssColor()};", "TextColor");
		}

		async void UpdateImage(ImageCell imageCell)
		{
			if (_image is null)
				return;

			try
			{
				var source = imageCell.ImageSource;
				var result = source is null ? null : await ((IImageSource)source).GetPlatformImageAsync(_mauiContext);
				if (_disposed || source != imageCell.ImageSource)
					return;
				_image.SetPaintable(result?.Value);
				_image.SetVisible(result?.Value is not null);
			}
			catch (Exception ex)
			{
				_mauiContext.CreateLogger<CellRow>()?.LogWarning(ex, "Failed to load ImageCell image");
			}
		}

		public void Dispose()
		{
			if (_disposed)
				return;
			_disposed = true;
			if (_cell is not null)
				_cell.PropertyChanged -= OnCellPropertyChanged;
			_observer?.Dispose();
			_observer = null;
			if (_hostedView is { } view && view.Handler?.PlatformView is Gtk.Widget native && native.GetParent() == Widget)
				Widget.Remove(native);
		}
	}
#pragma warning restore CS0618 // Type or member is obsolete
}
