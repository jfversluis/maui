using System.Runtime.InteropServices;

namespace Microsoft.Maui.Platforms.Linux.Gtk4.Tests;

internal static class GtkTestMainLoop
{
	public static bool Iterate()
	{
		// SAFETY: Null selects GLib's process-owned default context; never block.
		return unsafe (g_main_context_iteration(0, false));
	}

	public static bool Pending()
	{
		// SAFETY: Null selects GLib's process-owned default context.
		return unsafe (g_main_context_pending(0));
	}

	/// <safety>Pass null or a live GLib main context.</safety>
	[DllImport("libglib-2.0.so.0")]
	[return: MarshalAs(UnmanagedType.Bool)]
	static unsafe extern bool g_main_context_iteration(nint context, [MarshalAs(UnmanagedType.Bool)] bool mayBlock);

	/// <safety>Pass null or a live GLib main context.</safety>
	[DllImport("libglib-2.0.so.0")]
	[return: MarshalAs(UnmanagedType.Bool)]
	static unsafe extern bool g_main_context_pending(nint context);
}
