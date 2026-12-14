using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	/// <summary>
	/// Desktop GTK has no pull-to-refresh gesture, so the Linux refresh view shows a header with a
	/// refresh button and a spinner above the content. F5 and Ctrl+R also request a refresh.
	/// </summary>
	public partial class RefreshViewHandler : ViewHandler<IRefreshView, Gtk.Box>
	{
		HostedContentPanel? _content;
		Gtk.Box? _header;
		Gtk.Spinner? _spinner;
		Gtk.Button? _refreshButton;
		Gtk.EventControllerKey? _keyController;

		protected override Gtk.Box CreatePlatformView()
		{
			var box = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			box.AddCssClass("maui-refreshview");

			_header = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
			_header.SetHalign(Gtk.Align.Center);
			_header.SetMarginTop(4);
			_header.SetMarginBottom(4);

			_spinner = Gtk.Spinner.New();
			_spinner.SetVisible(false);
			_header.Append(_spinner);

			_refreshButton = Gtk.Button.NewFromIconName("view-refresh-symbolic");
			_refreshButton.AddCssClass("flat");
			_refreshButton.SetTooltipText("Refresh (F5)");
			_refreshButton.SetAccessibleText(Gtk.AccessibleProperty.Label, "Refresh");
			_header.Append(_refreshButton);

			_content = new HostedContentPanel();
			_content.Panel.SetVexpand(true);
			_content.Panel.SetHexpand(true);

			box.Append(_header);
			box.Append(_content.Panel);

			return box;
		}

		protected override void ConnectHandler(Gtk.Box platformView)
		{
			base.ConnectHandler(platformView);

			if (_refreshButton is not null)
				_refreshButton.OnClicked += OnRefreshClicked;

			_keyController = Gtk.EventControllerKey.New();
			_keyController.OnKeyPressed += OnKeyPressed;
			platformView.AddController(_keyController);
		}

		protected override void DisconnectHandler(Gtk.Box platformView)
		{
			if (_refreshButton is not null)
				_refreshButton.OnClicked -= OnRefreshClicked;

			if (_keyController is not null)
			{
				_keyController.OnKeyPressed -= OnKeyPressed;
				platformView.RemoveController(_keyController);
				_keyController = null;
			}

			_spinner?.Stop();
			_content?.Clear();

			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			var view = VirtualView;
			if (view is null || _content is null)
				return Size.Zero;

			var headerHeight = MeasureHeaderHeight();
			var content = _content.Measure(widthConstraint, Math.Max(0, heightConstraint - headerHeight));

			var width = ResolveLength(content.Width, view.Width, view.MinimumWidth, view.MaximumWidth, widthConstraint);
			var height = ResolveLength(content.Height + headerHeight, view.Height, view.MinimumHeight, view.MaximumHeight, heightConstraint);

			return new Size(width, height);
		}

		public override void PlatformArrange(Rect rect)
		{
			base.PlatformArrange(rect);

			_content?.Arrange(new Size(rect.Width, Math.Max(0, rect.Height - MeasureHeaderHeight())));
		}

		double MeasureHeaderHeight()
		{
			if (_header is null || !_header.GetVisible())
				return 0;

			_header.Measure(Gtk.Orientation.Vertical, -1, out _, out var natural, out _, out _);
			return natural + _header.GetMarginTop() + _header.GetMarginBottom();
		}

		void OnRefreshClicked(Gtk.Button sender, EventArgs args) => RequestRefresh();

		bool OnKeyPressed(Gtk.EventControllerKey sender, Gtk.EventControllerKey.KeyPressedSignalArgs args)
		{
			var isRefreshKey = args.Keyval == Gdk.Constants.KEY_F5 ||
				(args.Keyval is Gdk.Constants.KEY_r or Gdk.Constants.KEY_R && args.State.HasFlag(Gdk.ModifierType.ControlMask));

			if (!isRefreshKey)
				return false;

			RequestRefresh();
			return true;
		}

		void RequestRefresh()
		{
			if (VirtualView is IRefreshView refreshView && refreshView.IsEnabled && refreshView.IsRefreshEnabled && !refreshView.IsRefreshing)
				refreshView.IsRefreshing = true;
		}

		// The button stays sensitive while refreshing (RequestRefresh ignores repeats): an insensitive
		// button drops keyboard focus out of the view, which would stop F5/Ctrl+R from reaching it.
		static void UpdateEnabled(IRefreshViewHandler handler, IRefreshView refreshView)
		{
			if (handler is RefreshViewHandler { _refreshButton: { } button })
				button.SetSensitive(refreshView.IsEnabled && refreshView.IsRefreshEnabled);
		}

		public static void MapIsRefreshing(IRefreshViewHandler handler, IRefreshView refreshView)
		{
			if (handler is RefreshViewHandler { _spinner: { } spinner })
			{
				spinner.SetVisible(refreshView.IsRefreshing);
				spinner.SetSpinning(refreshView.IsRefreshing);
			}

			UpdateEnabled(handler, refreshView);
		}

		public static void MapContent(IRefreshViewHandler handler, IRefreshView refreshView)
		{
			_ = handler.MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");

			if (handler is RefreshViewHandler { _content: { } content })
			{
				content.SetView(refreshView.Content, handler.MauiContext);
				refreshView.InvalidateMeasure();
			}
		}

		public static void MapRefreshColor(IRefreshViewHandler handler, IRefreshView refreshView)
		{
			if (handler is not RefreshViewHandler { _spinner: { } spinner, _refreshButton: { } button })
				return;

			var color = refreshView.RefreshColor.ToColor();
			var css = color is null ? null : $"color: {color.ToCssColor()};";
			spinner.UpdateCss(css);
			button.UpdateCss(css);
		}

		public static void MapRefreshViewBackground(IRefreshViewHandler handler, IView view) =>
			handler.PlatformView.UpdateBackground(view);

		internal static void MapIsRefreshEnabled(IRefreshViewHandler handler, IRefreshView refreshView) =>
			UpdateEnabled(handler, refreshView);

		public static void MapIsEnabled(IRefreshViewHandler handler, IRefreshView refreshView)
		{
			ViewHandler.MapIsEnabled(handler, refreshView);
			UpdateEnabled(handler, refreshView);
		}
	}
}
