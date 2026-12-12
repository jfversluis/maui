#nullable disable

namespace Microsoft.Maui.Controls.Handlers.Items
{
	public partial class GroupableItemsViewHandler<TItemsView> : SelectableItemsViewHandler<TItemsView> where TItemsView : GroupableItemsView
	{
		public static void MapIsGrouped(GroupableItemsViewHandler<TItemsView> handler, GroupableItemsView itemsView)
		{
			if (handler.Controller is { } controller)
				CollectionViewController.MapIsGrouped(controller, itemsView);
		}

		// A group header template can switch the list between the plain and templated item factories.
		static void MapGroupHeaderTemplate(GroupableItemsViewHandler<TItemsView> handler, GroupableItemsView itemsView) =>
			handler.UpdateItemTemplate();
	}
}
