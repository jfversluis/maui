using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.Handlers;
using Xunit;

namespace Microsoft.Maui.DeviceTests.Handlers.Layout
{
	public partial class LayoutHandlerTests
	{
		string GetNativeText(Gtk.Widget view) =>
			(view as Gtk.Label)?.GetText();

		double GetNativeChildCount(LayoutHandler layoutHandler) =>
			GetNativeChildCount(layoutHandler.PlatformView);

		double GetNativeChildCount(object platformView) =>
			GetChildren((Gtk.Widget)platformView).Count;

		IReadOnlyList<Gtk.Widget> GetNativeChildren(LayoutHandler layoutHandler) =>
			GetChildren(layoutHandler.PlatformView);

		static List<Gtk.Widget> GetChildren(Gtk.Widget parent)
		{
			var views = new List<Gtk.Widget>();

			for (var child = parent.GetFirstChild(); child is not null; child = child.GetNextSibling())
				views.Add(child);

			return views;
		}

		async Task AssertZIndexOrder(IReadOnlyList<Gtk.Widget> children)
		{
			// Lots of ways we could compare the two lists, but dumping them both to comma-separated strings
			// makes it easy to give the test useful output

			string expected = await InvokeOnMainThreadAsync(() =>
			{
				return children.OrderBy(platformView => GetNativeText(platformView))
					.Aggregate("", (str, platformView) => str + (str.Length > 0 ? ", " : "") + GetNativeText(platformView));
			});

			string actual = await InvokeOnMainThreadAsync(() =>
			{
				return children.Aggregate("", (str, platformView) => str + (str.Length > 0 ? ", " : "") + GetNativeText(platformView));
			});

			Assert.Equal(expected, actual);
		}
	}
}
