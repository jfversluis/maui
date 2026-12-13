using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Platform;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls
{
	public partial class Toolbar
	{
		Gtk.HeaderBar? _headerBar;
		Gtk.Button? _backButton;
		Gtk.Image? _titleIconImage;
		CancellationTokenSource? _titleIconLoadCts;
		Gtk.Box? _itemsBox;
		Gtk.MenuButton? _overflowButton;
		Gtk.Box? _overflowBox;
		Gtk.Widget? _defaultTitleWidget;
		Gtk.Widget? _titleViewWidget;
		readonly List<(ToolbarItem Item, Gtk.Button Button)> _itemButtons = new();
		CancellationTokenSource? _iconsCts;

		partial void OnHandlerChanging(IElementHandler oldHandler, IElementHandler newHandler)
		{
			if (newHandler is null || !ReferenceEquals(oldHandler?.PlatformView, newHandler.PlatformView))
			{
				StopTrackingToolbarItems(OnToolbarItemPropertyChanged);
				CancelIconLoads();
				_titleIconLoadCts?.Cancel();
				_titleIconLoadCts?.Dispose();
				_titleIconLoadCts = null;
				_titleIconImage = null;
				if (_backButton is not null)
					_backButton.OnClicked -= OnBackButtonClicked;
				_itemButtons.Clear();
				_headerBar = null;
				_backButton = null;
				_itemsBox = null;
				_overflowButton = null;
				_overflowBox = null;
				_defaultTitleWidget = null;
				_titleViewWidget = null;
			}
		}

		Gtk.HeaderBar? EnsureChrome(IToolbarHandler handler)
		{
			if (handler.PlatformView is not Gtk.HeaderBar headerBar)
				return null;

			if (ReferenceEquals(headerBar, _headerBar))
				return headerBar;

			_headerBar = headerBar;
			_defaultTitleWidget = headerBar.GetTitleWidget();

			_backButton = Gtk.Button.NewFromIconName("go-previous-symbolic");
			_backButton.AddCssClass("flat");
			_backButton.SetValign(Gtk.Align.Center);
			_backButton.SetVisible(false);
			_backButton.OnClicked += OnBackButtonClicked;
			headerBar.PackStart(_backButton);

			_titleIconImage = Gtk.Image.New();
			_titleIconImage.SetPixelSize(24);
			_titleIconImage.SetVisible(false);
			headerBar.PackStart(_titleIconImage);

			// PackEnd places the first packed widget furthest right, so the overflow menu goes first.
			_overflowBox = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			var popover = Gtk.Popover.New();
			popover.SetChild(_overflowBox);
			_overflowButton = Gtk.MenuButton.New();
			_overflowButton.SetIconName("view-more-symbolic");
			_overflowButton.AddCssClass("flat");
			_overflowButton.SetValign(Gtk.Align.Center);
			_overflowButton.SetTooltipText("More options");
			_overflowButton.SetPopover(popover);
			_overflowButton.SetVisible(false);
			headerBar.PackEnd(_overflowButton);

			_itemsBox = Gtk.Box.New(Gtk.Orientation.Horizontal, 4);
			_itemsBox.SetValign(Gtk.Align.Center);
			headerBar.PackEnd(_itemsBox);

			return headerBar;
		}

		void OnBackButtonClicked(Gtk.Button sender, EventArgs args)
		{
			Handler?.MauiContext?.GetOptionalPlatformWindow()?.GetWindow()?.BackButtonClicked();
		}

		internal static void MapIsVisible(IToolbarHandler handler, Toolbar toolbar)
		{
			toolbar.EnsureChrome(handler)?.SetVisible(toolbar.IsVisible);
		}

		internal static void MapBackButtonVisible(IToolbarHandler handler, Toolbar toolbar) =>
			toolbar.UpdateBackButton(handler);

		internal static void MapBackButtonEnabled(IToolbarHandler handler, Toolbar toolbar) =>
			toolbar.UpdateBackButton(handler);

		internal static void MapBackButtonTitle(IToolbarHandler handler, Toolbar toolbar) =>
			toolbar.UpdateBackButton(handler);

		internal static void MapBackButtonAccessibilityLabel(IToolbarHandler handler, Toolbar toolbar) =>
			toolbar.UpdateBackButton(handler);

		void UpdateBackButton(IToolbarHandler handler)
		{
			if (EnsureChrome(handler) is null || _backButton is null)
				return;

			_backButton.SetVisible(BackButtonVisible);
			_backButton.SetSensitive(BackButtonEnabled);

			var title = BackButtonTitle;
			if (string.IsNullOrEmpty(title))
			{
				_backButton.SetIconName("go-previous-symbolic");
			}
			else
			{
				var content = Gtk.Box.New(Gtk.Orientation.Horizontal, 4);
				content.Append(Gtk.Image.NewFromIconName("go-previous-symbolic"));
				content.Append(Gtk.Label.New(title));
				_backButton.SetChild(content);
			}

			var label = string.IsNullOrEmpty(BackButtonAccessibilityLabel) ? (string.IsNullOrEmpty(title) ? "Back" : title) : BackButtonAccessibilityLabel;
			_backButton.SetTooltipText(label);
			_backButton.SetAccessibleText(Gtk.AccessibleProperty.Label, label);
			UpdateIconColors();
		}

		internal static void MapBarBackground(IToolbarHandler handler, Toolbar toolbar)
		{
			var color = (toolbar.BarBackground as SolidColorBrush)?.Color;
			toolbar.EnsureChrome(handler)?.UpdateCss(color is null ? null : $"background: {color.ToCssColor()};", "BarBackground");
		}

		internal static void MapBarTextColor(IToolbarHandler handler, Toolbar toolbar)
		{
			if (toolbar.EnsureChrome(handler) is null)
				return;

			var color = toolbar.BarTextColor;
			toolbar._defaultTitleWidget?.UpdateCss(color is null ? null : $"color: {color.ToCssColor()};", "BarTextColor");
			toolbar.UpdateIconColors();
		}

		internal static void MapIconColor(IToolbarHandler handler, Toolbar toolbar)
		{
			if (toolbar.EnsureChrome(handler) is not null)
				toolbar.UpdateIconColors();
		}

		string? GetIconColorCss()
		{
			var color = IconColor ?? BarTextColor;
			return color is null ? null : $"color: {color.ToCssColor()};";
		}

		void UpdateIconColors()
		{
			var css = GetIconColorCss();
			_backButton?.UpdateCss(css, "ToolbarIconColor");
			_overflowButton?.UpdateCss(css, "ToolbarIconColor");
			foreach (var (_, button) in _itemButtons)
				button.UpdateCss(css, "ToolbarIconColor");
		}

		internal static void MapTitleView(IToolbarHandler handler, Toolbar toolbar)
		{
			if (toolbar.EnsureChrome(handler) is not { } headerBar)
				return;

			var mauiContext = handler.MauiContext;
			var widget = toolbar.TitleView is { } titleView && mauiContext is not null
				? (Gtk.Widget)titleView.ToPlatform(mauiContext)
				: null;

			if (ReferenceEquals(widget, toolbar._titleViewWidget))
				return;

			toolbar._titleViewWidget = widget;
			headerBar.SetTitleWidget(widget ?? toolbar._defaultTitleWidget);
		}

		internal static void MapTitleIcon(IToolbarHandler handler, Toolbar toolbar)
		{
			if (toolbar.EnsureChrome(handler) is null || toolbar._titleIconImage is not { } image)
				return;

			toolbar._titleIconLoadCts?.Cancel();
			toolbar._titleIconLoadCts?.Dispose();
			toolbar._titleIconLoadCts = null;
			image.Clear();

			if (toolbar.TitleIcon is not { IsEmpty: false } source || handler.MauiContext is not { } mauiContext)
			{
				image.SetVisible(false);
				return;
			}

			image.SetVisible(true);
			var cts = toolbar._titleIconLoadCts = new CancellationTokenSource();
			_ = LoadIconAsync(source, image, mauiContext, cts.Token);
		}

		internal static void MapToolbarItems(IToolbarHandler handler, Toolbar toolbar) =>
			toolbar.UpdateToolbarItems(handler);

		void UpdateToolbarItems(IToolbarHandler handler)
		{
			if (EnsureChrome(handler) is null || _itemsBox is null || _overflowBox is null || _overflowButton is null)
				return;

			CancelIconLoads();
			_itemButtons.Clear();
			while (_itemsBox.GetFirstChild() is Gtk.Widget child)
				_itemsBox.Remove(child);
			while (_overflowBox.GetFirstChild() is Gtk.Widget child)
				_overflowBox.Remove(child);

			var cts = _iconsCts = new CancellationTokenSource();
			var hasSecondary = false;

			foreach (var item in GetVisibleToolbarItems(OnToolbarItemPropertyChanged))
			{
				var secondary = item.Order == ToolbarItemOrder.Secondary;
				var button = CreateToolbarItemButton(handler, item, secondary, cts.Token);
				if (secondary)
				{
					_overflowBox.Append(button);
					hasSecondary = true;
				}
				else
				{
					PlatformBadge.UpdateToolbarItem(button, item);
					_itemsBox.Append(button);
					_itemButtons.Add((item, button));
				}
			}

			_overflowButton.SetVisible(hasSecondary);
			UpdateIconColors();
		}

		Gtk.Button CreateToolbarItemButton(IToolbarHandler handler, ToolbarItem item, bool secondary, CancellationToken cancellationToken)
		{
			var button = Gtk.Button.New();
			button.AddCssClass("flat");
			button.SetSensitive(item.IsEnabled);

			var text = item.Text ?? string.Empty;
			var name = AutomationProperties.GetName(item);
			var accessibleLabel = string.IsNullOrWhiteSpace(name) ? text : name;
			if (!string.IsNullOrWhiteSpace(accessibleLabel))
			{
				button.SetTooltipText(accessibleLabel);
				button.SetAccessibleText(Gtk.AccessibleProperty.Label, accessibleLabel);
			}

			if (!secondary && item.IconImageSource is { IsEmpty: false } icon && handler.MauiContext is { } mauiContext)
			{
				var image = Gtk.Image.New();
				image.SetPixelSize(20);
				button.SetChild(image);
				_ = LoadIconAsync(icon, image, mauiContext, cancellationToken);
			}
			else
			{
				button.SetLabel(text);
				if (secondary && button.GetChild() is Gtk.Label label)
					label.SetXalign(0);
			}

			button.OnClicked += (_, _) =>
			{
				if (secondary)
					_overflowButton?.Popdown();
				if (item.IsEnabled)
					((IMenuItemController)item).Activate();
			};

			return button;
		}

		static async Task LoadIconAsync(ImageSource source, Gtk.Image image, IMauiContext mauiContext, CancellationToken cancellationToken)
		{
			try
			{
				var texture = (await source.GetPlatformImageAsync(mauiContext))?.Value;
				if (texture is null || cancellationToken.IsCancellationRequested)
					return;

				GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
				{
					if (!cancellationToken.IsCancellationRequested)
						image.SetFromPaintable(texture);
					return false;
				});
			}
			catch (OperationCanceledException)
			{
			}
			catch (Exception ex)
			{
				mauiContext.CreateLogger<Toolbar>()?.LogWarning(ex, "Failed to load toolbar item icon");
			}
		}

		void CancelIconLoads()
		{
			_iconsCts?.Cancel();
			_iconsCts?.Dispose();
			_iconsCts = null;
		}

		void OnToolbarItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == nameof(ToolbarItem.IsVisible) && sender is ToolbarItem visibilityItem)
			{
				RefreshToolbarItemVisibility(visibilityItem);
				return;
			}

			if (e.PropertyName is nameof(ToolbarItem.BadgeText) or nameof(ToolbarItem.BadgeColor) or nameof(ToolbarItem.BadgeTextColor))
			{
				foreach (var (item, button) in _itemButtons)
				{
					if (ReferenceEquals(item, sender))
						PlatformBadge.UpdateToolbarItem(button, item);
				}
				return;
			}

			if (e.PropertyName is nameof(ToolbarItem.Text) or nameof(ToolbarItem.IsEnabled) or nameof(ToolbarItem.IconImageSource) or nameof(ToolbarItem.Order))
				Handler?.UpdateValue(nameof(ToolbarItems));
		}
	}
}
