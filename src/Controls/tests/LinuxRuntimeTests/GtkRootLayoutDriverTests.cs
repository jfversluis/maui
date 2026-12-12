using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class GtkRootLayoutDriverTests
{
	[GtkRuntimeFact]
	public void Driver_ReleasesNestedOwnership_RearmsOnMap_AndBoundsFailureRetries()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var parent = LayoutPanel.NewWithProperties([]);
		using var child = LayoutPanel.NewWithProperties([]);
		var parentView = new RecordingView();
		var childView = new RecordingView();
		var logger = new RecordingLogger();
		using var parentDriver = new RootLayoutDriver(parent, () => parentView, () => logger);
		using var childDriver = new RootLayoutDriver(child, () => childView, () => logger);
		parent.AddChild(child);
		parent.SetChildBounds(child, 0, 0, 200, 100);
		using var window = Gtk.Window.New();
		window.SetChild(parent);
		window.SetDefaultSize(300, 200);
		window.Present();
		try
		{
			Frames(parent);
			Assert.True(parentView.Measures > 0);
			Assert.Equal(0, childView.Measures);

			parent.RemoveChild(child);
			window.SetChild(child);
			Frames(child);
			Assert.True(childView.Measures > 0);

			child.IsExternallyManaged = true;
			var previous = childView.Measures;
			Frames(child);
			Assert.Equal(previous, childView.Measures);

			child.IsExternallyManaged = false;
			child.SetVisible(false);
			child.SetVisible(true);
			Frames(child);
			Assert.True(childView.Measures > previous);

			childView.ThrowOnMeasure = true;
			child.LayoutDirty = true;
			Frames(child);
			Assert.Equal(1, logger.Errors);
			previous = childView.Measures;
			Frames(child);
			Assert.Equal(previous, childView.Measures);
			Assert.Equal(1, logger.Errors);

			child.LayoutDirty = true;
			Frames(child);
			Assert.Equal(2, logger.Errors);
			childView.ThrowOnMeasure = false;
			child.LayoutDirty = true;
			previous = childView.Arranges;
			Frames(child);
			Assert.True(childView.Arranges > previous);

			childDriver.Dispose();
			previous = childView.Measures;
			child.LayoutDirty = true;
			child.SetVisible(false);
			child.SetVisible(true);
			Frames(child);
			Assert.Equal(previous, childView.Measures);
		}
		finally
		{
			window.SetChild(null);
			window.Destroy();
		}
	}

	static void Frames(Gtk.Widget widget)
	{
		int frames = 0;
		var id = widget.AddTickCallback((sender, clock) => { frames++; return true; });
		var timer = Stopwatch.StartNew();
		try
		{
			while (frames < 3 && timer.Elapsed < TimeSpan.FromSeconds(5))
			{
				GtkTestMainLoop.Iterate();
				Thread.Sleep(1);
			}
			Assert.True(frames >= 3, "GTK frame clock did not advance.");
		}
		finally
		{
			widget.RemoveTickCallback(id);
		}
	}

	// The driver lays out through IView.Measure/Arrange, which reach these overrides without a handler.
	sealed class RecordingView : ContentView
	{
		public int Measures { get; set; }
		public int Arranges { get; set; }
		public bool ThrowOnMeasure { get; set; }

		protected override Size MeasureOverride(double widthConstraint, double heightConstraint)
		{
			Measures++;
			if (ThrowOnMeasure)
				throw new InvalidOperationException("Expected test layout exception");
			return new Size(widthConstraint, heightConstraint);
		}

		protected override Size ArrangeOverride(Rect bounds)
		{
			Arranges++;
			return bounds.Size;
		}
	}

	sealed class RecordingLogger : ILogger
	{
		public int Errors { get; set; }
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
		public bool IsEnabled(LogLevel logLevel) => true;
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			Assert.NotNull(exception);
			Assert.Equal(LogLevel.Error, logLevel);
			Errors++;
		}
	}

}
