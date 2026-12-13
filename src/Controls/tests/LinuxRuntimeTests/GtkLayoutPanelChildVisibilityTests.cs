using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class GtkLayoutPanelChildVisibilityTests
{
	[GtkRuntimeFact]
	public void AddChild_DrawsChildTransparentUntilItIsArranged()
	{
		Gtk.Module.Initialize();

		using var window = Gtk.Window.New();
		using var panel = LayoutPanel.NewWithProperties([]);
		var child = Gtk.Entry.New();
		window.SetDefaultSize(320, 240);
		window.SetChild(panel);
		window.Present();
		Pump();

		try
		{
			panel.AddChild(child);
			Pump();

			// The page's first frame is painted before the root layout pass runs.
			// An unarranged child must not be drawn piled up at the panel origin,
			// but it stays mapped so focus and accessibility keep working.
			Assert.Equal(0, child.GetOpacity());
			Assert.True(child.GetMapped());

			panel.SetChildBounds(child, 10, 20, 100, 30);

			Assert.Equal(1, child.GetOpacity());
		}
		finally
		{
			panel.RemoveChild(child);
			window.Destroy();
		}
	}

	[GtkRuntimeTheory]
	[InlineData(false)]
	[InlineData(true)]
	public void Child_IsAllocatedAtLeastItsMinimumSize(bool arrangedBelowMinimum)
	{
		Gtk.Module.Initialize();

		using var window = Gtk.Window.New();
		using var panel = LayoutPanel.NewWithProperties([]);
		var child = Gtk.Entry.New();
		window.SetDefaultSize(320, 240);
		window.SetChild(panel);
		window.Present();
		Pump();

		try
		{
			panel.AddChild(child);
			if (arrangedBelowMinimum)
				panel.SetChildBounds(child, 0, 0, 5, 3);
			panel.QueueAllocate();
			var frames = 0;
			// Stay below the frames after which the panel reveals children it never arranged.
			panel.AddTickCallback((_, _) => ++frames < 2);
			var deadline = DateTime.UtcNow.AddSeconds(5);
			while (frames < 2 && DateTime.UtcNow < deadline)
			{
				Pump();
				Thread.Sleep(10);
			}

			Assert.True(frames >= 2, "The panel was not laid out.");
			Assert.True(child.ComputeBounds(panel, out var allocation));

			// Allocating below the CSS minimum makes GTK log negative sizes for the inner text.
			child.Measure(Gtk.Orientation.Horizontal, -1, out var minWidth, out _, out _, out _);
			child.Measure(Gtk.Orientation.Vertical, -1, out var minHeight, out _, out _, out _);
			Assert.True(minWidth > 1);
			Assert.True(allocation.GetWidth() >= minWidth, $"width {allocation.GetWidth()} < minimum {minWidth}");
			Assert.True(allocation.GetHeight() >= minHeight, $"height {allocation.GetHeight()} < minimum {minHeight}");
			Assert.True(child.GetWidth() >= 0 && child.GetHeight() >= 0, $"content {child.GetWidth()}x{child.GetHeight()}");
		}
		finally
		{
			panel.RemoveChild(child);
			window.Destroy();
		}
	}

	[GtkRuntimeFact]
	public void ChildArrangedWithZeroHeight_IsNotDrawnAsAOnePixelLine()
	{
		Gtk.Module.Initialize();

		using var window = Gtk.Window.New();
		using var panel = LayoutPanel.NewWithProperties([]);
		// Like an unsized BoxView, which every platform measures and arranges at zero height.
		var child = Gtk.DrawingArea.New();
		window.SetDefaultSize(320, 240);
		window.SetChild(panel);
		window.Present();
		Pump();

		try
		{
			panel.AddChild(child);
			panel.SetChildBounds(child, 0, 20, 300, 0);
			panel.QueueAllocate();
			var frames = 0;
			panel.AddTickCallback((_, _) => ++frames < 2);
			var deadline = DateTime.UtcNow.AddSeconds(5);
			while (frames < 2 && DateTime.UtcNow < deadline)
			{
				Pump();
				Thread.Sleep(10);
			}

			Assert.True(frames >= 2, "The panel was not laid out.");
			Assert.Equal(300, child.GetWidth());
			Assert.Equal(0, child.GetHeight());
		}
		finally
		{
			panel.RemoveChild(child);
			window.Destroy();
		}
	}

	[GtkRuntimeFact]
	public void OpacitySetWhileUnarranged_IsAppliedWhenArranged()
	{
		Gtk.Module.Initialize();

		using var panel = LayoutPanel.NewWithProperties([]);
		var child = Gtk.Label.New("fading in");

		panel.AddChild(child);
		LayoutPanel.SetOpacity(child, 0.4);
		Assert.Equal(0, child.GetOpacity());

		panel.SetChildBounds(child, 0, 0, 100, 30);
		Assert.Equal(0.4, child.GetOpacity(), 2);

		LayoutPanel.SetOpacity(child, 0.7);
		Assert.Equal(0.7, child.GetOpacity(), 2);
		panel.RemoveChild(child);
	}

	[GtkRuntimeFact]
	public void CrossPlatformArrange_RevealsChildrenTheLayoutDidNotArrange()
	{
		Gtk.Module.Initialize();

		using var panel = LayoutPanel.NewWithProperties([]);
		var child = Gtk.Label.New("arranged by a handler that reports no bounds");

		panel.AddChild(child);
		panel.CrossPlatformLayout = new NoArrangeLayout();
		panel.CrossPlatformArrange(new Rect(0, 0, 320, 240));

		Assert.Equal(1, child.GetOpacity());
		panel.RemoveChild(child);
	}

	[GtkRuntimeFact]
	public void ChildThatIsNeverArranged_IsDrawnAfterAFewFrames()
	{
		Gtk.Module.Initialize();

		using var window = Gtk.Window.New();
		using var panel = LayoutPanel.NewWithProperties([]);
		var child = Gtk.Label.New("no layout pass will arrange this");
		window.SetDefaultSize(320, 240);
		window.SetChild(panel);
		window.Present();

		try
		{
			panel.AddChild(child);
			Assert.Equal(0, child.GetOpacity());

			var deadline = DateTime.UtcNow.AddSeconds(5);
			while (child.GetOpacity() == 0 && DateTime.UtcNow < deadline)
				GLib.MainContext.Default().Iteration(true);

			Assert.Equal(1, child.GetOpacity());
		}
		finally
		{
			panel.RemoveChild(child);
			window.Destroy();
		}
	}

	[GtkRuntimeFact]
	public void RemovingAnUnarrangedChild_RestoresItsOpacity()
	{
		Gtk.Module.Initialize();

		using var panel = LayoutPanel.NewWithProperties([]);
		using var other = LayoutPanel.NewWithProperties([]);
		var child = Gtk.Label.New("moved before it was arranged");

		panel.AddChild(child);
		panel.RemoveChild(child);
		Assert.Equal(1, child.GetOpacity());

		other.AddChild(child);
		other.SetChildBounds(child, 0, 0, 10, 10);
		Assert.Equal(1, child.GetOpacity());
		other.RemoveChild(child);
	}

	static void Pump()
	{
		var context = GLib.MainContext.Default();
		for (var i = 0; i < 50 && context.Pending(); i++)
			context.Iteration(false);
	}

	sealed class NoArrangeLayout : ICrossPlatformLayout
	{
		public Size CrossPlatformMeasure(double widthConstraint, double heightConstraint) => Size.Zero;

		public Size CrossPlatformArrange(Rect bounds) => bounds.Size;
	}
}
