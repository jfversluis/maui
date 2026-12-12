using System.Diagnostics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Xunit;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

public partial class WindowSizingTests
{
	sealed class ReentrantPage : ContentPage
	{
		public Action? OnNextMeasure { get; set; }

		protected override Size MeasureOverride(double widthConstraint, double heightConstraint)
		{
			var result = base.MeasureOverride(widthConstraint, heightConstraint);
			var callback = OnNextMeasure;
			OnNextMeasure = null;
			callback?.Invoke();
			return result;
		}
	}

	sealed class ReentrantGrid : Grid
	{
		public Action? OnNextMeasure { get; set; }
		public int Measurements { get; set; }
		public int Arrangements { get; set; }
		public bool ArrangedBeforeMeasure { get; set; }

		public ReentrantGrid() => Add(new Label { Text = "Reentrant allocation" });

		protected override Size MeasureOverride(double widthConstraint, double heightConstraint)
		{
			Measurements++;
			var result = base.MeasureOverride(widthConstraint, heightConstraint);
			var callback = OnNextMeasure;
			OnNextMeasure = null;
			callback?.Invoke();
			return result;
		}

		protected override Size ArrangeOverride(Rect bounds)
		{
			Arrangements++;
			ArrangedBeforeMeasure |= Measurements == 0;
			return base.ArrangeOverride(bounds);
		}
	}

	sealed class AllocationLifecycleChecks(Application app, ITestOutputHelper output, Action<Exception?> finish)
	{
		Window _window = null!;
		Window _oldWindow = null!;
		Gtk.Window _native = null!;
		Gtk.Widget _root = null!;
		ReentrantPage _page = null!;
		ReentrantGrid _grid = null!;
		int _step;
		int _arrangementsAtDisconnect;
		Size _retiredWindowSize;
		readonly Stopwatch _clock = new();

		public void Start()
		{
			_grid = new();
			_page = new() { Content = _grid };
			_window = new(_page);
			app.OpenWindow(_window);
			_native = (Gtk.Window)_window.Handler!.PlatformView!;
			_root = ((WindowHandler)_window.Handler!).RootContainer;
			_clock.Restart();
			GLib.Functions.TimeoutAdd(0, 50, Tick);
		}

		void Apply()
		{
			switch (_step)
			{
				case 1:
					_oldWindow = _window;
					_retiredWindowSize = new(_window.Width, _window.Height);
					_window = new Window(_page);
					_oldWindow.Handler!.SetVirtualView(_window);
					break;
				case 2:
					_native.SetDefaultSize(640, 460);
					break;
				case 3:
					var oldPage = _page;
					_page = new() { Content = _grid = new() };
					oldPage.Handler!.SetVirtualView(_page);
					break;
				case 4:
					_page.OnNextMeasure = () =>
					{
						var handler = _page.Handler!;
						_page = new() { Content = _grid = new() };
						handler.SetVirtualView(_page);
					};
					_native.SetDefaultSize(600, 440);
					break;
				case 5:
					_grid.OnNextMeasure = () =>
					{
						var handler = _grid.Handler!;
						_grid = new();
						handler.SetVirtualView(_grid);
					};
					LayoutPanel.InvalidateLayout((Gtk.Widget)_grid.Handler!.PlatformView!);
					break;
				case 6:
					// The replacement Grid is not the page's content, so disconnect during the page's measure.
					_page.OnNextMeasure = () =>
					{
						_arrangementsAtDisconnect = _grid.Arrangements;
						_grid.Handler!.DisconnectHandler();
					};
					LayoutPanel.InvalidateLayout((Gtk.Widget)_page.Handler!.PlatformView!);
					break;
				case 7:
					_native.SetDefaultSize(650, 470);
					break;
			}
			_clock.Restart();
		}

		bool ReplacementArranged() =>
			_grid.Handler?.PlatformView is Gtk.Widget panel &&
			panel.GetAllocatedWidth() == (int)_page.Width &&
			((IView)_grid[0]).Frame.Width > 0;

		bool Tick()
		{
			try
			{
				if (_clock.ElapsedMilliseconds < 500)
					return true;

				var nativePage = (Gtk.Widget)_page.Handler!.PlatformView!;
				var ready = _window.Width == _root.GetAllocatedWidth() &&
					_window.Height == _root.GetAllocatedHeight() &&
					_page.Width == nativePage.GetAllocatedWidth() &&
					_page.Height == nativePage.GetAllocatedHeight() &&
					(_step switch
					{
						5 => ReplacementArranged(),
						< 6 => _grid.Width == _page.Width && _grid.Height == _page.Height,
						_ => _grid.Handler?.PlatformView == null,
					});
				if (!ready && _clock.Elapsed < TimeSpan.FromSeconds(5))
					return true;
				output.WriteLine($"allocation lifecycle {_step}: window {_window.Width}x{_window.Height}, page {_page.Frame}, grid {_grid.Frame}, measure {_grid.Measurements}, arrange {_grid.Arrangements}");
				Assert.Equal(_root.GetAllocatedWidth(), _window.Width);
				Assert.Equal(_root.GetAllocatedHeight(), _window.Height);
				Assert.True(_window.Width > 0 && _window.Height > 0);
				if (_step >= 1)
					Assert.Equal(_retiredWindowSize, new Size(_oldWindow.Width, _oldWindow.Height));
				Assert.Equal(nativePage.GetAllocatedWidth(), _page.Width);
				Assert.Equal(nativePage.GetAllocatedHeight(), _page.Height);
				if (_step < 5)
				{
					Assert.Equal(_page.Width, _grid.Width);
					Assert.Equal(_page.Height, _grid.Height);
				}
				if (_step == 5)
				{
					// The page still owns the retired Grid, so (as on every platform) only the handler's
					// native panel and the replacement's children are laid out; the replacement's own Frame is not.
					var panel = (Gtk.Widget)_grid.Handler!.PlatformView!;
					Assert.Same(_grid, _grid.Handler.VirtualView);
					Assert.Equal(_page.Width, panel.GetAllocatedWidth());
					Assert.Equal(_page.Height, panel.GetAllocatedHeight());
					Assert.True(ReplacementArranged(), $"Replacement child frame: {((IView)_grid[0]).Frame}");
					Assert.False(_grid.ArrangedBeforeMeasure, "A replacement must not be arranged with the previous view's measurement.");
				}
				if (_step >= 6)
				{
					// IElementHandler.DisconnectHandler releases the platform view but leaves the element's Handler set.
					Assert.Null(_grid.Handler?.PlatformView);
					Assert.Equal(_arrangementsAtDisconnect, _grid.Arrangements);
				}
				if (++_step <= 7)
				{
					Apply();
					return true;
				}
			}
			catch (Exception ex)
			{
				_native.Close();
				finish(ex);
				return false;
			}
			_native.Close();
			finish(null);
			return false;
		}
	}
}
