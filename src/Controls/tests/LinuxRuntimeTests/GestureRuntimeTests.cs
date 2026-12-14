using System.Diagnostics;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

#pragma warning disable CS0618 // ListView and its cells are obsolete

[Collection("GTK runtime")]
public class GestureRuntimeTests
{
	[GtkRuntimeFact]
	public void RealPointerInput_DrivesTapLongPressDragAndDropAndSwipe()
	{
		var app = new GestureTestHost();
		app.Run([]);
		Assert.Null(app.Failure);
		Assert.True(app.Completed);
	}

	sealed class GestureTestHost : RuntimeTestApplication
	{
		public Exception? Failure { get; set; }
		public bool Completed { get; set; }
		protected override string ApplicationId => $"com.maui.tests.gestures.p{Environment.ProcessId}";
		protected override MauiAppBuilder CreateMauiAppBuilder() => MauiApp.CreateBuilder().UseMauiApp<TestApplication>();

		protected override void OnStarted()
		{
			GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, 500, () =>
			{
				RunAssertions();
				return false;
			});
		}

		async void RunAssertions()
		{
			var previousContext = SynchronizationContext.Current;
			SynchronizationContext.SetSynchronizationContext(new GtkTestSynchronizationContext());
			var app = (TestApplication)Application;
			var window = app.Windows[0];
			var gtkWindow = (Gtk.Window)window.Handler!.PlatformView!;
			try
			{
				var xid = await FindWindow(window.Title!);

				Point? inWindow = null, inTarget = null, inHeader = null;
				var taps = 0;
				var tap = new TapGestureRecognizer();
				tap.Tapped += (_, e) =>
				{
					taps++;
					inWindow = e.GetPosition(null);
					inTarget = e.GetPosition(app.Target);
					inHeader = e.GetPosition(app.Header);
				};
				var longPresses = 0;
				var states = new List<GestureStatus>();
				var longPress = new LongPressGestureRecognizer { MinimumPressDuration = 300 };
				longPress.LongPressed += (_, _) => longPresses++;
				longPress.LongPressing += (_, e) => states.Add(e.Status);
				app.Target.GestureRecognizers.Add(tap);
				app.Target.GestureRecognizers.Add(longPress);

				var (tx, ty) = PointIn(gtkWindow, app.Target, 30, 20);
				await Xdo("mousemove", "--window", xid, $"{tx}", $"{ty}");
				await Xdo("click", "1");
				await WaitFor(() => taps == 1, "tap");
				Assert.Equal(0, longPresses);
				Assert.Equal(30, inTarget!.Value.X, 1);
				Assert.Equal(20, inTarget.Value.Y, 1);
				Assert.Equal(30, inHeader!.Value.X, 1);
				Assert.Equal(20 + app.Header.Height, inHeader.Value.Y, 1);
				Assert.True(inWindow!.Value.Y > inTarget.Value.Y, $"Window position {inWindow} should include the header above the target.");

				await Xdo("mousedown", "1");
				await WaitFor(() => longPresses == 1, "long press");
				await Xdo("mouseup", "1");
				await WaitFor(() => states.Contains(GestureStatus.Completed), "long press completion");
				await Task.Delay(300);
				Assert.Equal(1, taps);
				Assert.Equal(GestureStatus.Started, states[0]);

				DataPackageView? dropped = null;
				var dropCompleted = false;
				var drag = new DragGestureRecognizer();
				drag.DragStarting += (_, e) =>
				{
					e.Data.Text = "payload";
					e.Data.Properties["Source"] = app.Source;
				};
				drag.DropCompleted += (_, _) => dropCompleted = true;
				var drop = new DropGestureRecognizer();
				drop.Drop += (_, e) => dropped = e.Data;
				app.Source.GestureRecognizers.Add(drag);
				app.Target.GestureRecognizers.Remove(longPress);
				app.Target.GestureRecognizers.Add(drop);

				var (sx, sy) = PointIn(gtkWindow, app.Source, 40, 40);
				var (dx, dy) = PointIn(gtkWindow, app.Target, 40, 40);
				await DragSlowly(xid, (sx, sy), (dx, dy));
				await WaitFor(() => dropped is not null && dropCompleted, "drop");
				Assert.Equal("payload", await dropped!.GetTextAsync());
				Assert.Same(app.Source, dropped.Properties["Source"]);

				var swipes = new List<SwipeDirection>();
				var swipe = new SwipeGestureRecognizer { Direction = SwipeDirection.Left | SwipeDirection.Right };
				swipe.Swiped += (_, e) => swipes.Add(e.Direction);
				app.Header.GestureRecognizers.Add(swipe);

				// A slow drag (pausing before release) is still a swipe once it passes Threshold.
				await DragSlowly(xid, PointIn(gtkWindow, app.Header, 20, 30), PointIn(gtkWindow, app.Header, 170, 30));
				await WaitFor(() => swipes.Count == 1, "swipe");
				Assert.Equal(SwipeDirection.Right, swipes[0]);
				await DragSlowly(xid, PointIn(gtkWindow, app.Header, 100, 30), PointIn(gtkWindow, app.Header, 60, 30));
				await Task.Delay(300);
				Assert.Single(swipes);

				// A slow drag (velocity is zero at release) still pages the carousel in the drag direction.
				var dragging = new List<bool>();
				app.Carousel.PropertyChanged += (_, e) =>
				{
					if (e.PropertyName == nameof(CarouselView.IsDragging))
						dragging.Add(app.Carousel.IsDragging);
				};
				await DragSlowly(xid, PointIn(gtkWindow, app.Carousel, 250, 50), PointIn(gtkWindow, app.Carousel, 100, 50));
				await WaitFor(() => app.Carousel.Position == 1, "carousel swipe to the next item");
				Assert.Equal("b", app.Carousel.CurrentItem);
				Assert.Equal([true, false], dragging);
				await DragSlowly(xid, PointIn(gtkWindow, app.Carousel, 100, 50), PointIn(gtkWindow, app.Carousel, 250, 50));
				await WaitFor(() => app.Carousel.Position == 0, "carousel swipe to the previous item");
				await DragSlowly(xid, PointIn(gtkWindow, app.Carousel, 150, 50), PointIn(gtkWindow, app.Carousel, 130, 50));
				await Task.Delay(300);
				Assert.Equal(0, app.Carousel.Position);

				// An Execute swipe invokes once it passes the revealed items, not most of a wide row.
				var executed = 0;
				((SwipeItem)app.Swipe.RightItems[0]).Invoked += (_, _) => executed++;
				await DragSlowly(xid, PointIn(gtkWindow, app.Swipe, 380, 25), PointIn(gtkWindow, app.Swipe, 260, 25));
				await WaitFor(() => executed == 1, "execute swipe");
				await WaitFor(() => !((ISwipeView)app.Swipe).IsOpen, "execute swipe close");

				var swipeTaps = 0;
				app.Swipe.GestureRecognizers.Add(new TapGestureRecognizer { NumberOfTapsRequired = 2, Command = new Command(() => swipeTaps++) });
				var (wx, wy) = PointIn(gtkWindow, app.Swipe, 100, 25);
				await Xdo("mousemove", "--window", xid, $"{wx}", $"{wy}");
				await Xdo("click", "--repeat", "2", "--delay", "80", "1");
				await WaitFor(() => swipeTaps == 1, "double tap on the SwipeView");

				// A double tap inside a CollectionView item reaches the item, not GTK's row activation.
				var itemTaps = 0;
				app.List.ItemTemplate = new DataTemplate(() =>
				{
					var label = new Label { HeightRequest = 40 };
					label.SetBinding(Label.TextProperty, ".");
					label.GestureRecognizers.Add(new TapGestureRecognizer { NumberOfTapsRequired = 2, Command = new Command(() => itemTaps++) });
					return label;
				});
				app.List.ItemsSource = new[] { "one", "two" };
				await WaitFor(() => TryFindDescendant<Gtk.Label>((Gtk.Widget)app.List.Handler!.PlatformView!)?.GetText() == "one", "collection item realized");
				var itemLabel = FindDescendant<Gtk.Label>((Gtk.Widget)app.List.Handler!.PlatformView!);
				var (ix, iy) = PointIn(gtkWindow, itemLabel, 10, 10);
				await Xdo("mousemove", "--window", xid, $"{ix}", $"{iy}");
				await Xdo("click", "--repeat", "2", "--delay", "80", "1");
				await WaitFor(() => itemTaps == 1, "double tap on a CollectionView item");

				// After a refresh started from the header button, F5 still reaches the RefreshView.
				var refreshes = 0;
				app.Refresh.Command = new Command(async () =>
				{
					refreshes++;
					await Task.Delay(1000);
					app.Refresh.IsRefreshing = false;
				});
				var refreshButton = FindDescendant<Gtk.Button>((Gtk.Widget)app.Refresh.Handler!.PlatformView!);
				var (rx, ry) = PointIn(gtkWindow, refreshButton, refreshButton.GetWidth() / 2.0, refreshButton.GetHeight() / 2.0);
				await Xdo("mousemove", "--window", xid, $"{rx}", $"{ry}");
				await Xdo("click", "1");
				await WaitFor(() => refreshes == 1 && !app.Refresh.IsRefreshing, "refresh button click");
				Assert.True(gtkWindow.GetFocus() == refreshButton, $"Focus moved to {gtkWindow.GetFocus()?.GetType().Name ?? "nothing"} after the refresh.");
				await Xdo("key", "F5");
				await WaitFor(() => refreshes == 2, "F5 refresh after a button refresh");

				// A secondary click on a ListView row opens its context actions; choosing one activates the MenuItem.
				var deleted = 0;
				app.Legacy.ItemTemplate = new DataTemplate(() =>
				{
					var cell = new TextCell();
					cell.SetBinding(TextCell.TextProperty, ".");
					var delete = new MenuItem { Text = "Delete", IsDestructive = true };
					delete.Clicked += (_, _) => deleted++;
					cell.ContextActions.Add(new MenuItem { Text = "Detail" });
					cell.ContextActions.Add(delete);
					return cell;
				});
				app.Legacy.ItemsSource = new[] { "row one", "row two" };
				await WaitFor(() => TryFindDescendant<Gtk.Label>((Gtk.Widget)app.Legacy.Handler!.PlatformView!)?.GetText() == "row one", "ListView row realized");
				var rowLabel = FindDescendant<Gtk.Label>((Gtk.Widget)app.Legacy.Handler!.PlatformView!);
				var (lx, ly) = PointIn(gtkWindow, rowLabel, 10, 8);
				await Xdo("mousemove", "--window", xid, $"{lx}", $"{ly}");
				await Xdo("click", "3");
				Gtk.Button? deleteButton = null;
				await WaitFor(() => (deleteButton = FindContextAction(rowLabel, "Delete")) is { } b && b.GetMapped(), "ListView context menu");
				// The popover is a separate native surface, so activate its button with real key input.
				Assert.True(deleteButton!.GrabFocus());
				await Xdo("key", "Return");
				await WaitFor(() => deleted == 1, "ListView context action click");
				Assert.True(deleteButton!.HasCssClass("destructive-action"));
				Completed = true;
			}
			catch (Exception ex)
			{
				Failure = ex;
				Console.WriteLine(ex);
			}
			finally
			{
				SynchronizationContext.SetSynchronizationContext(previousContext);
				gtkWindow.Close();
			}
		}

		static (int X, int Y) PointIn(Gtk.Window window, View view, double x, double y) =>
			PointIn(window, (Gtk.Widget)view.Handler!.PlatformView!, x, y);

		static (int X, int Y) PointIn(Gtk.Window window, Gtk.Widget widget, double x, double y)
		{
			var point = Graphene.Point.Alloc();
			point.Init((float)x, (float)y);
			Assert.True(widget.ComputePoint(window, point, out var result));
			window.GetSurfaceTransform(out var offsetX, out var offsetY);
			return ((int)Math.Round(result.X + offsetX), (int)Math.Round(result.Y + offsetY));
		}

		static async Task DragSlowly(string xid, (int X, int Y) from, (int X, int Y) to)
		{
			await Xdo("mousemove", "--window", xid, $"{from.X}", $"{from.Y}");
			await Xdo("mousedown", "1");
			for (var i = 1; i <= 20; i++)
			{
				await Xdo("mousemove", "--window", xid, $"{from.X + (to.X - from.X) * i / 20}", $"{from.Y + (to.Y - from.Y) * i / 20}");
				await Task.Delay(30);
			}
			await Task.Delay(200);
			await Xdo("mouseup", "1");
		}

		static Gtk.Button? FindContextAction(Gtk.Widget rowContent, string text)
		{
			for (var row = rowContent.GetParent(); row is not null; row = row.GetParent())
			{
				for (var child = row.GetFirstChild(); child is not null; child = child.GetNextSibling())
				{
					if (child is Gtk.Popover popover && FindButton(popover, text) is { } button)
						return button;
				}
			}
			return null;

			static Gtk.Button? FindButton(Gtk.Widget widget, string text)
			{
				if (widget is Gtk.Button button && button.GetLabel() == text)
					return button;
				for (var child = widget.GetFirstChild(); child is not null; child = child.GetNextSibling())
				{
					if (FindButton(child, text) is { } match)
						return match;
				}
				return null;
			}
		}

		static T FindDescendant<T>(Gtk.Widget widget) where T : Gtk.Widget =>
			TryFindDescendant<T>(widget) ?? throw new InvalidOperationException($"No {typeof(T).Name} below {widget.GetType().Name}.");

		static T? TryFindDescendant<T>(Gtk.Widget widget) where T : Gtk.Widget
		{
			for (var child = widget.GetFirstChild(); child is not null; child = child.GetNextSibling())
			{
				if ((child as T ?? TryFindDescendant<T>(child)) is { } match)
					return match;
			}
			return null;
		}

		static async Task<string> FindWindow(string title)
		{
			var deadline = DateTime.UtcNow.AddSeconds(5);
			while (true)
			{
				var (exitCode, output) = await RunXdotool("search", "--onlyvisible", "--name", title);
				if (exitCode == 0 && output.Length > 0)
					return output.Split('\n')[0];
				Assert.True(DateTime.UtcNow < deadline, $"The '{title}' window was never mapped.");
				await Task.Delay(50);
			}
		}

		static async Task Xdo(params string[] args)
		{
			var (exitCode, output) = await RunXdotool(args);
			Assert.True(exitCode == 0, $"xdotool {string.Join(' ', args)} failed: {output}");
		}

		// Real pointer input through the X server, as a user would send it.
		static async Task<(int ExitCode, string Output)> RunXdotool(params string[] args)
		{
			using var xdotool = Process.Start(new ProcessStartInfo("xdotool", args)
			{
				RedirectStandardOutput = true,
				RedirectStandardError = true,
			})!;
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			var output = await xdotool.StandardOutput.ReadToEndAsync(timeout.Token);
			var error = await xdotool.StandardError.ReadToEndAsync(timeout.Token);
			await xdotool.WaitForExitAsync(timeout.Token);
			return (xdotool.ExitCode, (output + error).Trim());
		}

		static async Task WaitFor(Func<bool> condition, string what)
		{
			var deadline = DateTime.UtcNow.AddSeconds(10);
			while (!condition())
			{
				Assert.True(DateTime.UtcNow < deadline, $"The {what} was not recognized.");
				await Task.Delay(16);
			}
		}
	}

	public sealed class TestApplication : Application
	{
		public Label Header { get; } = new() { Text = "header", HeightRequest = 60 };
		public BoxView Target { get; } = new() { Color = Colors.Red, WidthRequest = 200, HeightRequest = 100, HorizontalOptions = LayoutOptions.Start };
		public BoxView Source { get; } = new() { Color = Colors.Blue, WidthRequest = 100, HeightRequest = 100, HorizontalOptions = LayoutOptions.Start };
		public CarouselView Carousel { get; } = new()
		{
			ItemsSource = new[] { "a", "b", "c" },
			ItemTemplate = new DataTemplate(() =>
			{
				var label = new Label();
				label.SetBinding(Label.TextProperty, ".");
				return label;
			}),
			WidthRequest = 300,
			HeightRequest = 100,
			HorizontalOptions = LayoutOptions.Start,
		};

		public SwipeView Swipe { get; } = new()
		{
			Content = new Label { Text = "swipe content", BackgroundColor = Colors.LightGray },
			RightItems = new SwipeItems(new[] { new SwipeItem { Text = "Delete", BackgroundColor = Colors.Red } }) { Mode = SwipeMode.Execute },
			WidthRequest = 400,
			HeightRequest = 50,
			HorizontalOptions = LayoutOptions.Start,
		};

		public CollectionView List { get; } = new() { HeightRequest = 100, WidthRequest = 300, HorizontalOptions = LayoutOptions.Start };

		public ListView Legacy { get; } = new() { HeightRequest = 100, WidthRequest = 300, HorizontalOptions = LayoutOptions.Start };

		public RefreshView Refresh { get; } = new() { Content = new Label { Text = "refresh content" }, HeightRequest = 80 };

		protected override Window CreateWindow(IActivationState? activationState) =>
			new(new ContentPage { Content = new VerticalStackLayout { Header, Target, Source, Carousel, new Button { Text = "outside" }, Swipe, List, Refresh, Legacy } })
			{
				Title = $"Gestures p{Environment.ProcessId}",
			};
	}

	sealed class GtkTestSynchronizationContext : SynchronizationContext
	{
		public override void Post(SendOrPostCallback callback, object? state) =>
			GLib.Functions.IdleAdd(0, () => { callback(state); return false; });
	}
}
