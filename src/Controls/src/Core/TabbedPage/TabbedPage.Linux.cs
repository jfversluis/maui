#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Maui.Controls.Platform;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls
{
	public partial class TabbedPage
	{
		Gtk.Notebook? _notebook;
		bool _syncingNotebook;

		static Gtk.Widget? OnCreatePlatformView(ViewHandler<ITabbedView, Gtk.Widget> handler) =>
			(handler.VirtualView as TabbedPage)?.CreatePlatformView();

		Gtk.Widget CreatePlatformView()
		{
			var notebook = Gtk.Notebook.New();
			notebook.SetHexpand(true);
			notebook.SetVexpand(true);
			notebook.SetScrollable(true);
			notebook.OnSwitchPage += OnNotebookSwitchPage;
			_notebook = notebook;
			return notebook;
		}

		void OnNotebookSwitchPage(Gtk.Notebook sender, Gtk.Notebook.SwitchPageSignalArgs args)
		{
			if (_syncingNotebook)
				return;

			var index = (int)args.PageNum;
			if (index >= 0 && index < Children.Count)
				CurrentPage = Children[index];
		}

		void SyncTabs()
		{
			if (_notebook is null || Handler?.MauiContext is not { } mauiContext)
				return;

			_syncingNotebook = true;
			try
			{
				var desired = new List<Gtk.Widget>(Children.Count);
				foreach (var page in Children)
					desired.Add((Gtk.Widget)page.ToPlatform(mauiContext));

				for (var i = _notebook.GetNPages() - 1; i >= 0; i--)
				{
					var existing = _notebook.GetNthPage(i);
					if (existing is null || !desired.Contains(existing))
						_notebook.RemovePage(i);
				}

				for (var i = 0; i < desired.Count; i++)
				{
					var widget = desired[i];
					var current = _notebook.PageNum(widget);
					if (current < 0)
						_notebook.InsertPage(widget, CreateTabLabel(Children[i]), i);
					else
					{
						if (current != i)
							_notebook.ReorderChild(widget, i);
						_notebook.SetTabLabel(widget, CreateTabLabel(Children[i]));
					}
				}

				SyncCurrentPage();
			}
			finally
			{
				_syncingNotebook = false;
			}

			UpdateTabColors();
		}

		Gtk.Widget CreateTabLabel(Page page)
		{
			var label = Gtk.Label.New(page.Title ?? string.Empty);
			var color = page == CurrentPage ? SelectedTabColor ?? BarTextColor : UnselectedTabColor ?? BarTextColor;
			if (color is not null)
				label.UpdateCss($"color: {color.ToCssColor()};", "TabColor");
			var header = PlatformBadge.CreateTabHeader(label, out var badge);
			PlatformBadge.Update(badge, GetBadgeText(page), GetBadgeColor(page), GetBadgeTextColor(page));
			return header;
		}

		void SyncCurrentPage()
		{
			if (_notebook is null || CurrentPage is null || Handler?.MauiContext is not { } mauiContext)
				return;

			var index = _notebook.PageNum((Gtk.Widget)CurrentPage.ToPlatform(mauiContext));
			if (index >= 0 && _notebook.GetCurrentPage() != index)
			{
				var wasSyncing = _syncingNotebook;
				_syncingNotebook = true;
				try
				{
					_notebook.SetCurrentPage(index);
				}
				finally
				{
					_syncingNotebook = wasSyncing;
				}
			}
		}

		void UpdateTabColors()
		{
			if (_notebook is null)
				return;

			var background = ((Paint?)BarBackground).ToCssBackground()
				?? (BarBackgroundColor is { } color ? new SolidPaint(color).ToCssBackground() : null);
			_notebook.UpdateSelectorCss("* > header", background, "BarBackground");

			for (var i = 0; i < _notebook.GetNPages() && i < Children.Count; i++)
			{
				if (_notebook.GetNthPage(i) is { } child)
					_notebook.SetTabLabel(child, CreateTabLabel(Children[i]));
			}
		}

		internal static void MapBarBackground(ITabbedViewHandler handler, TabbedPage view) =>
			view.UpdateTabColors();

		internal static void MapBarBackgroundColor(ITabbedViewHandler handler, TabbedPage view) =>
			view.UpdateTabColors();

		internal static void MapBarTextColor(ITabbedViewHandler handler, TabbedPage view) =>
			view.UpdateTabColors();

		internal static void MapUnselectedTabColor(ITabbedViewHandler handler, TabbedPage view) =>
			view.UpdateTabColors();

		internal static void MapSelectedTabColor(ITabbedViewHandler handler, TabbedPage view) =>
			view.UpdateTabColors();

		internal static void MapItemsSource(ITabbedViewHandler handler, TabbedPage view) =>
			view.SyncTabs();

		internal static void MapItemTemplate(ITabbedViewHandler handler, TabbedPage view) =>
			view.SyncTabs();

		internal static void MapSelectedItem(ITabbedViewHandler handler, TabbedPage view) =>
			view.SyncCurrentPage();

		internal static void MapCurrentPage(ITabbedViewHandler handler, TabbedPage view)
		{
			view.SyncCurrentPage();
			view.UpdateTabColors();
		}
	}
}
