#nullable disable

namespace Microsoft.Maui.Controls.Handlers.Items
{
	public partial class SelectableItemsViewHandler<TItemsView> : StructuredItemsViewHandler<TItemsView> where TItemsView : SelectableItemsView
	{
		public static void MapSelectedItem(SelectableItemsViewHandler<TItemsView> handler, SelectableItemsView itemsView)
		{
			if (handler.Controller is { } controller)
				CollectionViewController.MapSelectedItem(controller, itemsView);
		}

		public static void MapSelectedItems(SelectableItemsViewHandler<TItemsView> handler, SelectableItemsView itemsView)
		{
			if (handler.Controller is { } controller)
				CollectionViewController.MapSelectedItems(controller, itemsView);
		}

		public static void MapSelectionMode(SelectableItemsViewHandler<TItemsView> handler, SelectableItemsView itemsView)
		{
			if (handler.Controller is { } controller)
				CollectionViewController.MapSelectionMode(controller, itemsView);
		}
	}
}
