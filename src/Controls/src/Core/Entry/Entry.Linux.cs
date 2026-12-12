#nullable disable
namespace Microsoft.Maui.Controls
{
	public partial class Entry
	{
		public static void MapText(EntryHandler handler, Entry entry) =>
			MapText((IEntryHandler)handler, entry);

		public static void MapText(IEntryHandler handler, Entry entry) =>
			EntryHandler.MapText(handler, entry);
	}
}
