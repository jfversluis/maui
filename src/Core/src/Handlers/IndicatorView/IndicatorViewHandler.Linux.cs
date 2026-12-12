using System;
using System.Collections.Generic;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform.Gtk;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class IndicatorViewHandler : ViewHandler<IIndicatorView, Gtk.Box>
	{
		const double DefaultIndicatorSize = 6;
		const int IndicatorSpacing = 6;

		readonly List<Gtk.DrawingArea> _indicators = new();
		Gtk.Widget? _layoutOverride;

		protected override Gtk.Box CreatePlatformView()
		{
			var box = Gtk.Box.New(Gtk.Orientation.Horizontal, IndicatorSpacing);
			box.SetHalign(Gtk.Align.Center);
			box.SetValign(Gtk.Align.Center);
			return box;
		}

		protected override void DisconnectHandler(Gtk.Box platformView)
		{
			ClearIndicators(platformView);
			RemoveLayoutOverride(platformView);
			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			if (GetLayoutOverride() is ILayout layout)
				return layout.Measure(widthConstraint, heightConstraint);

			return base.GetDesiredSize(widthConstraint, heightConstraint);
		}

		public override void PlatformArrange(Rect rect)
		{
			base.PlatformArrange(rect);

			if (GetLayoutOverride() is ILayout layout && _layoutOverride is not null)
			{
				_layoutOverride.SetSizeRequest((int)rect.Width, (int)rect.Height);
				layout.Arrange(new Rect(0, 0, rect.Width, rect.Height));
			}
		}

		public static void MapCount(IIndicatorViewHandler handler, IIndicatorView indicator) => Rebuild(handler);

		public static void MapPosition(IIndicatorViewHandler handler, IIndicatorView indicator) => Redraw(handler);

		public static void MapHideSingle(IIndicatorViewHandler handler, IIndicatorView indicator) => Rebuild(handler);

		public static void MapMaximumVisible(IIndicatorViewHandler handler, IIndicatorView indicator) => Rebuild(handler);

		public static void MapIndicatorSize(IIndicatorViewHandler handler, IIndicatorView indicator) => Rebuild(handler);

		public static void MapIndicatorColor(IIndicatorViewHandler handler, IIndicatorView indicator) => Redraw(handler);

		public static void MapSelectedIndicatorColor(IIndicatorViewHandler handler, IIndicatorView indicator) => Redraw(handler);

		public static void MapIndicatorShape(IIndicatorViewHandler handler, IIndicatorView indicator) => Redraw(handler);

		internal static void MapIndicatorsLayoutOverride(IIndicatorViewHandler handler, IIndicatorView indicator)
		{
			if (handler is not IndicatorViewHandler indicatorHandler)
				return;

			indicatorHandler.RemoveLayoutOverride(indicatorHandler.PlatformView);

			if ((indicator as ITemplatedIndicatorView)?.IndicatorsLayoutOverride is ILayout layout)
			{
				var mauiContext = handler.MauiContext
					?? throw new InvalidOperationException("MauiContext is required to display an indicator template.");

				indicatorHandler.ClearIndicators(indicatorHandler.PlatformView);
				var platformLayout = (Gtk.Widget)layout.ToPlatform(mauiContext);
				platformLayout.Unparent();
				indicatorHandler._layoutOverride = platformLayout;
				handler.PlatformView.Append(platformLayout);
			}
			else
			{
				indicatorHandler.RebuildIndicators();
			}

			handler.VirtualView.InvalidateMeasure();
		}

		static void Rebuild(IIndicatorViewHandler handler)
		{
			if (handler is IndicatorViewHandler indicatorHandler && indicatorHandler._layoutOverride is null)
			{
				indicatorHandler.RebuildIndicators();
				handler.VirtualView.InvalidateMeasure();
			}
		}

		static void Redraw(IIndicatorViewHandler handler)
		{
			if (handler is IndicatorViewHandler indicatorHandler)
			{
				foreach (var indicator in indicatorHandler._indicators)
					indicator.QueueDraw();
			}
		}

		ILayout? GetLayoutOverride() =>
			_layoutOverride is null ? null : (VirtualView as ITemplatedIndicatorView)?.IndicatorsLayoutOverride;

		void RemoveLayoutOverride(Gtk.Box platformView)
		{
			if (_layoutOverride is null)
				return;

			if (_layoutOverride.GetParent() == platformView)
				platformView.Remove(_layoutOverride);

			_layoutOverride = null;
		}

		void ClearIndicators(Gtk.Box platformView)
		{
			foreach (var indicator in _indicators)
				platformView.Remove(indicator);

			_indicators.Clear();
		}

		void RebuildIndicators()
		{
			ClearIndicators(PlatformView);

			if (VirtualView is not IIndicatorView indicatorView)
				return;

			var count = indicatorView.GetMaximumVisible();
			var size = indicatorView.IndicatorSize > 0 ? indicatorView.IndicatorSize : DefaultIndicatorSize;

			for (var i = 0; i < count; i++)
			{
				var index = i;
				var indicator = Gtk.DrawingArea.New();
				indicator.SetContentWidth((int)Math.Ceiling(size));
				indicator.SetContentHeight((int)Math.Ceiling(size));
				indicator.SetDrawFunc((area, cr, width, height) => DrawIndicator(area, cr, width, height, index));

				var click = Gtk.GestureClick.New();
				click.OnReleased += (_, _) =>
				{
					if (VirtualView is IIndicatorView view && view.IsEnabled)
						view.Position = index;
				};
				indicator.AddController(click);

				_indicators.Add(indicator);
				PlatformView.Append(indicator);
			}
		}

		void DrawIndicator(Gtk.DrawingArea area, Cairo.Context cr, int width, int height, int index)
		{
			if (VirtualView is not IIndicatorView indicatorView)
				return;

			var selected = index == indicatorView.Position;
			var color = (selected ? indicatorView.SelectedIndicatorColor : indicatorView.IndicatorColor).ToColor()
				?? (selected ? Colors.Black : Colors.LightGray);

			var canvas = new CairoCanvas(cr)
			{
				DisplayScale = area.GetScaleFactor(),
			};

			canvas.FillColor = color;

			var bounds = new Rect(0, 0, width, height);
			if (indicatorView.IsCircleShape() || indicatorView.IndicatorsShape is null)
				canvas.FillEllipse(bounds);
			else
				canvas.FillPath(indicatorView.IndicatorsShape.PathForBounds(bounds));
		}
	}
}
