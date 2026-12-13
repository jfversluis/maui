using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class TabbedPageBadgeTests
{
	[GtkRuntimeFact]
	public void TabBadges_FollowTheAttachedBadgeProperties()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var inbox = new ContentPage { Title = "Inbox" };
		var alerts = new ContentPage { Title = "Alerts" };
		var tabbedPage = new TabbedPage { Children = { inbox, alerts } };
		TabbedPage.SetBadgeText(inbox, "3");
		var notebook = (Gtk.Notebook)tabbedPage.ToPlatform(new MauiContext(app.Services));

		try
		{
			Assert.Equal("3", VisibleBadge(notebook, 0));
			Assert.Null(VisibleBadge(notebook, 1));
			Assert.Equal("Inbox", ((Gtk.Label)TabHeader(notebook, 0).GetFirstChild()!).GetText());

			TabbedPage.SetBadgeText(alerts, "");
			TabbedPage.SetBadgeColor(alerts, Colors.Green);
			Assert.Equal("", VisibleBadge(notebook, 1));

			TabbedPage.SetBadgeText(inbox, "99+");
			Assert.Equal("99+", VisibleBadge(notebook, 0));

			TabbedPage.SetBadgeText(inbox, null!);
			Assert.Null(VisibleBadge(notebook, 0));
		}
		finally
		{
			tabbedPage.Handler?.DisconnectHandler();
		}
	}

	static Gtk.Widget TabHeader(Gtk.Notebook notebook, int index) =>
		notebook.GetTabLabel(notebook.GetNthPage(index)!)!;

	static string? VisibleBadge(Gtk.Notebook notebook, int index) =>
		TabHeader(notebook, index).GetLastChild() is Gtk.Label badge && badge.HasCssClass("maui-badge") && badge.GetVisible()
			? badge.GetText()
			: null;
}
