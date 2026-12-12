#nullable disable
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Controls
{
	public partial class TemplatedView
	{
		static readonly OneTimeInitializationAction s_remappedForControls = new(RemapForControlsOnce);
		internal override void RemapForControls()
		{
			base.RemapForControls();
			s_remappedForControls.InvokeOnce();
		}

		static void RemapForControlsOnce()
		{
#if LINUX
			ContentViewHandler.Mapper.AppendToMappingForControls<TemplatedView, IContentViewHandler>(nameof(Maui.ILayout.ClipsToBounds), MapClipsToBounds);
			ContentViewHandler.Mapper.AppendToMappingForControls<TemplatedView, IContentViewHandler>(nameof(IView.Clip), MapClipsToBounds);
#endif
		}

#if LINUX
		// TemplatedView is not a Core ILayout, so Core never maps IsClippedToBounds for it. The Clip
		// mapping resets the overflow when the clip is removed, so both keys recompute it.
		static void MapClipsToBounds(IContentViewHandler handler, TemplatedView view) =>
			(handler.PlatformView as Gtk.Widget)?.SetOverflow(view.IsClippedToBounds || view.Clip is not null
				? Gtk.Overflow.Hidden
				: Gtk.Overflow.Visible);
#endif
	}
}
