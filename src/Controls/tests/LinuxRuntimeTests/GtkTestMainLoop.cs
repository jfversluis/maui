using System.Runtime.InteropServices;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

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

	/// <summary>
	/// Makes the current thread own GLib's default main context until the scope is disposed.
	/// </summary>
	/// <remarks>
	/// GirCore releases wrapped GObjects with <c>g_main_context_invoke</c>, which runs the release
	/// inline on any thread that can acquire the default context. A test that drives GTK without a
	/// running main loop leaves the context unowned, so a finalizer can drop the last reference to a
	/// WebKit object off the GTK thread and WebKit aborts the process. While the scope owns the
	/// context those releases are queued instead; disposing the scope collects the test's garbage
	/// and dispatches the queued releases on this thread before giving up ownership.
	/// </remarks>
	public static IDisposable OwnDefaultContext()
	{
		// SAFETY: Null selects GLib's process-owned default context.
		if (!unsafe (g_main_context_acquire(0)))
			throw new InvalidOperationException("Another thread owns the GLib default main context.");

		return new ContextOwnership();
	}

	/// <summary>
	/// Makes the current thread own GLib's default main context until the scope is disposed,
	/// without dispatching anything when the scope ends.
	/// </summary>
	/// <remarks>
	/// The .NET finalizer briefly owns the default context while GirCore releases a wrapped GObject
	/// inline through <c>g_main_context_invoke</c>, so acquisition retries until that release ends.
	/// </remarks>
	public static IDisposable AcquireDefaultContext()
	{
		var deadline = Environment.TickCount64 + 10_000;
		// SAFETY: Null selects GLib's process-owned default context.
		while (!unsafe (g_main_context_acquire(0)))
		{
			if (Environment.TickCount64 > deadline)
				throw new InvalidOperationException("Another thread kept the GLib default main context for 10 seconds.");

			Thread.Sleep(1);
		}

		return new ContextAcquisition();
	}

	sealed class ContextAcquisition : IDisposable
	{
		bool _disposed;

		public void Dispose()
		{
			if (_disposed)
				return;

			_disposed = true;
			// SAFETY: This thread acquired the default context in AcquireDefaultContext.
			unsafe
			{
				g_main_context_release(0);
			}
		}
	}

	sealed class ContextOwnership : IDisposable
	{
		bool _disposed;

		public void Dispose()
		{
			if (_disposed)
				return;

			_disposed = true;
			for (var pass = 0; pass < 3; pass++)
			{
				GC.Collect();
				GC.WaitForPendingFinalizers();
				while (Pending())
					Iterate();
			}

			// SAFETY: This thread acquired the default context in OwnDefaultContext.
			unsafe
			{
				g_main_context_release(0);
			}
		}
	}

	/// <safety>Pass null or a live GLib main context.</safety>
	[DllImport("libglib-2.0.so.0")]
	[return: MarshalAs(UnmanagedType.Bool)]
	static unsafe extern bool g_main_context_acquire(nint context);

	/// <safety>Pass a context the calling thread acquired.</safety>
	[DllImport("libglib-2.0.so.0")]
	static unsafe extern void g_main_context_release(nint context);

	/// <safety>Pass null or a live GLib main context.</safety>
	[DllImport("libglib-2.0.so.0")]
	[return: MarshalAs(UnmanagedType.Bool)]
	static unsafe extern bool g_main_context_iteration(nint context, [MarshalAs(UnmanagedType.Bool)] bool mayBlock);

	/// <safety>Pass null or a live GLib main context.</safety>
	[DllImport("libglib-2.0.so.0")]
	[return: MarshalAs(UnmanagedType.Bool)]
	static unsafe extern bool g_main_context_pending(nint context);
}
