using System;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Microsoft.Maui.Platform;

/// <summary>
/// Evaluates JavaScript in a WebKitGTK <see cref="WebKit.WebView"/> without exposing the
/// resulting <c>JSCValue</c> to managed code.
/// </summary>
/// <remarks>
/// GirCore wraps the transfer-full <c>JSCValue</c> returned by
/// <c>webkit_web_view_evaluate_javascript_finish</c> in a toggle-referenced object whose release
/// is queued onto the GLib main loop when the wrapper is collected or disposed. That release can
/// run after a navigation has destroyed the value's JavaScript context, or after JavaScriptCore has
/// handed the same value pointer to a newer wrapper, which crashes inside JavaScriptCore. These
/// helpers read the result and release the native value synchronously inside WebKit's completion
/// callback on the GTK thread, while its context is still alive.
/// </remarks>
internal static class WebViewJavaScriptExtensions
{
	const string WebKitLibrary = "libwebkitgtk-6.0.so.4";
	const string JavaScriptCoreLibrary = "libjavascriptcoregtk-6.0.so.1";
	const string GObjectLibrary = "libgobject-2.0.so.0";
	const string GLibLibrary = "libglib-2.0.so.0";

	/// <summary>
	/// Evaluates <paramref name="script"/> and returns the result converted with
	/// <c>jsc_value_to_string</c> (for example <c>"undefined"</c> for no value).
	/// Must be called on the GTK thread.
	/// </summary>
	public static Task<string?> EvaluateJavaScriptToStringAsync(this WebKit.WebView webView, string script)
	{
		ArgumentNullException.ThrowIfNull(webView);
		ArgumentNullException.ThrowIfNull(script);

		var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
		var state = GCHandle.Alloc(completion);
		var scriptUtf8 = Marshal.StringToCoTaskMemUTF8(script);
		try
		{
			// SAFETY: WebKit copies the UTF-8 script synchronously and retains the source
			// object until completion. The static callback releases the allocated GCHandle.
			unsafe
			{
				webkit_web_view_evaluate_javascript(
					webView.Handle.DangerousGetHandle(),
					scriptUtf8,
					-1,
					IntPtr.Zero,
					IntPtr.Zero,
					IntPtr.Zero,
					&OnEvaluated,
					GCHandle.ToIntPtr(state));
			}
		}
		catch
		{
			// SAFETY: Submission failed before the callback could take ownership.
			unsafe
			{
				state.Free();
			}
			throw;
		}
		finally
		{
			// WebKit copies the script before returning.
			// SAFETY: Release the UTF-8 allocation once, after WebKit has copied it.
			unsafe
			{
				Marshal.FreeCoTaskMem(scriptUtf8);
			}
			GC.KeepAlive(webView);
		}

		return completion.Task;
	}

	/// <summary>
	/// Evaluates <paramref name="script"/> for its side effects and discards the result.
	/// Must be called on the GTK thread.
	/// </summary>
	public static Task RunJavaScriptAsync(this WebKit.WebView webView, string script) =>
		webView.EvaluateJavaScriptToStringAsync(script);

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	static void OnEvaluated(IntPtr sourceObject, IntPtr result, IntPtr userData)
	{
		// SAFETY: This is the unmodified handle allocated for this one-shot callback.
		var state = unsafe (GCHandle.FromIntPtr(userData));
		var completion = (TaskCompletionSource<string?>)state.Target!;
		// SAFETY: The callback owns the handle and releases it exactly once.
		unsafe
		{
			state.Free();
		}

		try
		{
			IntPtr error = IntPtr.Zero;
			// SAFETY: WebKit supplies a live source/result pair to this callback and
			// writes at most one GError pointer to the initialized stack local.
			var value = unsafe (webkit_web_view_evaluate_javascript_finish(sourceObject, result, &error));
			if (value == IntPtr.Zero)
			{
				completion.TrySetException(new InvalidOperationException(ConsumeError(error)));
				return;
			}

			try
			{
				// SAFETY: The transfer-full JSCValue remains owned until the outer finally.
				var text = unsafe (jsc_value_to_string(value));
				try
				{
					// SAFETY: JSC returned a null-terminated UTF-8 allocation, freed below.
					completion.TrySetResult(unsafe (Marshal.PtrToStringUTF8(text)));
				}
				finally
				{
					// SAFETY: jsc_value_to_string returned this GLib-owned allocation.
					unsafe
					{
						g_free(text);
					}
				}
			}
			finally
			{
				// SAFETY: Release the one transfer-full reference returned by finish.
				unsafe
				{
					g_object_unref(value);
				}
			}
		}
		catch (Exception ex)
		{
			completion.TrySetException(ex);
		}
	}

	static string ConsumeError(IntPtr error)
	{
		if (error == IntPtr.Zero)
			return "WebKit JavaScript evaluation failed.";

		// GError layout: GQuark domain; gint code; gchar* message.
		// SAFETY: The failure result supplied a live GError with the documented ABI;
		// read its message before releasing the transfer-full error exactly once.
		var message = unsafe (Marshal.PtrToStringUTF8(((GError*)error)->Message)) ?? "WebKit JavaScript evaluation failed.";
		unsafe
		{
			g_error_free(error);
		}
		return message;
	}

	[StructLayout(LayoutKind.Sequential)]
	struct GError
	{
		public uint Domain;
		public int Code;
		public IntPtr Message;
	}

	/// <safety>Pass a live WebKit view, valid UTF-8 script and callback, and state valid until completion.</safety>
	[DllImport(WebKitLibrary)]
	static unsafe extern void webkit_web_view_evaluate_javascript(
		IntPtr webView,
		IntPtr script,
		nint length,
		IntPtr worldName,
		IntPtr sourceUri,
		IntPtr cancellable,
		delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void> callback,
		IntPtr userData);

	/// <safety>The source and result must be the live callback arguments; error must reference writable pointer storage.</safety>
	[DllImport(WebKitLibrary)]
	static unsafe extern IntPtr webkit_web_view_evaluate_javascript_finish(IntPtr webView, IntPtr result, IntPtr* error);

	/// <safety>The JSCValue must be live. Release the returned allocation with g_free.</safety>
	[DllImport(JavaScriptCoreLibrary)]
	static unsafe extern IntPtr jsc_value_to_string(IntPtr value);

	/// <safety>Release exactly one owned reference to a live GObject on its owning thread.</safety>
	[DllImport(GObjectLibrary)]
	static unsafe extern void g_object_unref(IntPtr instance);

	/// <safety>The pointer must be null or a GLib allocation not previously freed.</safety>
	[DllImport(GLibLibrary)]
	static unsafe extern void g_free(IntPtr memory);

	/// <safety>The pointer must identify an owned GError not previously freed.</safety>
	[DllImport(GLibLibrary)]
	static unsafe extern void g_error_free(IntPtr error);
}
