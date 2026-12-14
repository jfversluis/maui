using System.Diagnostics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Handlers.Compatibility;
using Microsoft.Maui.Hosting;
using Xunit;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

#pragma warning disable CS0618 // ListView is obsolete
[Collection("GTK runtime")]
public class ListViewRendererTests
{
	[GtkRuntimeFact]
	public void PullToRefresh_RefreshButtonRaisesRefreshingAndShowsSpinner()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var commandCount = 0;
		var refreshingCount = 0;
		var listView = new ListView
		{
			ItemsSource = new[] { "One", "Two" },
			IsPullToRefreshEnabled = true,
			RefreshCommand = new Command(() => commandCount++),
		};
		listView.Refreshing += (_, _) => refreshingCount++;
		var handler = new ListViewRenderer();
		handler.SetMauiContext(new MauiContext(app.Services));
		using var window = Gtk.Window.New();
		try
		{
			handler.SetVirtualView(listView);
			window.SetDefaultSize(400, 300);
			window.SetChild(handler.PlatformView);
			window.Present();
			WaitUntil(() => handler.PlatformView.GetAllocatedHeight() > 0);

			var button = FindRefreshButton(handler.PlatformView);
			var spinner = FindDescendant<Gtk.Spinner>(handler.PlatformView);
			Assert.True(button.IsDrawable());
			Assert.False(spinner.GetVisible());

			button.Activate();
			WaitUntil(() => refreshingCount == 1);
			Assert.Equal(1, commandCount);
			Assert.True(listView.IsRefreshing);
			Assert.True(spinner.GetVisible());
			Assert.True(spinner.GetSpinning());

			button.Activate();
			Pump(TimeSpan.FromMilliseconds(300));
			Assert.Equal(1, refreshingCount);

			listView.EndRefresh();
			Assert.False(spinner.GetVisible());
			Assert.False(spinner.GetSpinning());
		}
		finally
		{
			window.SetChild(null);
			((IElementHandler)handler).DisconnectHandler();
			window.Destroy();
		}
	}

	[GtkRuntimeFact]
	public void PullToRefresh_ButtonFollowsPullEnabledAndCommandCanExecute()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var canExecute = false;
		var command = new Command(() => { }, () => canExecute);
		var listView = new ListView { ItemsSource = new[] { "One" }, IsPullToRefreshEnabled = true, RefreshCommand = command };
		var handler = new ListViewRenderer();
		handler.SetMauiContext(new MauiContext(app.Services));
		try
		{
			handler.SetVirtualView(listView);
			var button = FindRefreshButton(handler.PlatformView);
			var bar = button.GetParent()!;
			Assert.False(bar.GetVisible());

			canExecute = true;
			command.ChangeCanExecute();
			Assert.True(bar.GetVisible());
			Assert.True(button.GetVisible());

			listView.IsPullToRefreshEnabled = false;
			Assert.False(bar.GetVisible());

			listView.IsRefreshing = true;
			Assert.True(bar.GetVisible());
			Assert.False(button.GetVisible());
			Assert.True(FindDescendant<Gtk.Spinner>(handler.PlatformView).GetVisible());
		}
		finally
		{
			((IElementHandler)handler).DisconnectHandler();
		}
	}

	static Gtk.Button FindRefreshButton(Gtk.Widget root) =>
		FindDescendant<Gtk.Button>(root, button => button.GetTooltipText() == "Refresh (F5)");

	static T FindDescendant<T>(Gtk.Widget widget, Func<T, bool>? predicate = null) where T : Gtk.Widget =>
		TryFindDescendant(widget, predicate) ?? throw new Xunit.Sdk.XunitException($"No {typeof(T).Name} found.");

	static T? TryFindDescendant<T>(Gtk.Widget widget, Func<T, bool>? predicate) where T : Gtk.Widget
	{
		if (widget is T match && (predicate is null || predicate(match)))
			return match;
		for (var child = widget.GetFirstChild(); child is not null; child = child.GetNextSibling())
		{
			if (TryFindDescendant(child, predicate) is { } found)
				return found;
		}
		return null;
	}

	static void Pump(TimeSpan duration)
	{
		var timer = Stopwatch.StartNew();
		while (timer.Elapsed < duration)
		{
			while (GLib.MainContext.Default().Pending())
				GLib.MainContext.Default().Iteration(false);
			Thread.Sleep(10);
		}
	}

	static void WaitUntil(Func<bool> condition)
	{
		var timeout = Stopwatch.StartNew();
		while (!condition() && timeout.Elapsed < TimeSpan.FromSeconds(10))
		{
			while (GLib.MainContext.Default().Pending())
				GLib.MainContext.Default().Iteration(false);
			Thread.Sleep(10);
		}
		Assert.True(condition(), "GTK did not reach the expected state before the timeout.");
	}
}
#pragma warning restore CS0618
