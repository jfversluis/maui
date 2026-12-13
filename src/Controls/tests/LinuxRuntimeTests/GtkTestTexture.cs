using System.Runtime.InteropServices;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

internal static class GtkTestTexture
{
	public static void Download(Gdk.Texture texture, byte[] data, nuint stride)
	{
		ArgumentNullException.ThrowIfNull(texture);
		ArgumentNullException.ThrowIfNull(data);
		if (stride < checked((nuint)texture.GetWidth() * 4) ||
			(nuint)data.Length < checked(stride * (nuint)texture.GetHeight()))
			throw new ArgumentException("The pixel buffer must cover every texture row.", nameof(data));

		// GL textures download through g_main_context_invoke on the default context and spin until it
		// runs. GLib only runs it inline for the context owner, so own the context for the download
		// instead of spinning forever when this thread is not driving a main loop.
		using var ownership = GtkTestMainLoop.AcquireDefaultContext();

		// SAFETY: The checked buffer covers all rows at the requested stride.
		// The marshaller pins it and KeepAlive retains the native texture across the call.
		unsafe
		{
			gdk_texture_download(texture.Handle.DangerousGetHandle(), data, stride);
		}
		GC.KeepAlive(texture);
	}

	/// <safety>Pass a live texture and a pinned buffer covering its full height at the specified stride.</safety>
	[DllImport("libgtk-4.so.1")]
	static unsafe extern void gdk_texture_download(nint texture, [Out] byte[] data, nuint stride);
}
