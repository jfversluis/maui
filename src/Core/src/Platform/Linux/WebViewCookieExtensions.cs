using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Microsoft.Maui.Platform;

/// <summary>
/// Reads and writes cookies in the WebKitGTK cookie manager of a <see cref="WebKit.WebView"/>'s
/// network session.
/// </summary>
/// <remarks>
/// Like <see cref="WebViewJavaScriptExtensions"/>, these helpers complete the asynchronous
/// WebKit calls in unmanaged callbacks so that the transfer-full <c>SoupCookie</c> list is read
/// and released synchronously on the GTK thread instead of through GirCore wrappers.
/// </remarks>
internal static class WebViewCookieExtensions
{
	const string WebKitLibrary = "libwebkitgtk-6.0.so.4";
	const string SoupLibrary = "libsoup-3.0.so.0";
	const string GLibLibrary = "libglib-2.0.so.0";

	/// <summary>
	/// Adds <paramref name="cookies"/> to the web view's cookie manager. Must be called on the GTK thread.
	/// </summary>
	public static Task AddCookiesAsync(this WebKit.WebView webView, Uri uri, CookieCollection cookies)
	{
		ArgumentNullException.ThrowIfNull(webView);
		ArgumentNullException.ThrowIfNull(uri);
		ArgumentNullException.ThrowIfNull(cookies);

		if (cookies.Count == 0)
			return Task.CompletedTask;

		var manager = GetCookieManager(webView);
		var tasks = new Task[cookies.Count];
		for (var i = 0; i < cookies.Count; i++)
			tasks[i] = AddCookieAsync(manager, uri, cookies[i]);

		GC.KeepAlive(webView);
		return Task.WhenAll(tasks);
	}

	/// <summary>
	/// Gets the cookies that WebKit would send to <paramref name="uri"/>. Must be called on the GTK thread.
	/// </summary>
	public static Task<IReadOnlyList<Cookie>> GetCookiesAsync(this WebKit.WebView webView, Uri uri)
	{
		ArgumentNullException.ThrowIfNull(webView);
		ArgumentNullException.ThrowIfNull(uri);

		var completion = new TaskCompletionSource<IReadOnlyList<Cookie>>(TaskCreationOptions.RunContinuationsAsynchronously);
		var state = GCHandle.Alloc(completion);
		var uriUtf8 = Marshal.StringToCoTaskMemUTF8(uri.AbsoluteUri);
		try
		{
			// SAFETY: WebKit copies the UTF-8 URI synchronously and keeps the manager alive until
			// the callback runs. The static callback releases the allocated GCHandle.
			unsafe
			{
				webkit_cookie_manager_get_cookies(GetCookieManager(webView), uriUtf8, IntPtr.Zero, &OnGotCookies, GCHandle.ToIntPtr(state));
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
			// SAFETY: Release the UTF-8 allocation once, after WebKit has copied it.
			unsafe
			{
				Marshal.FreeCoTaskMem(uriUtf8);
			}
			GC.KeepAlive(webView);
		}

		return completion.Task;
	}

	static IntPtr GetCookieManager(WebKit.WebView webView)
	{
		// SAFETY: Both getters return transfer-none objects owned by the live web view and its
		// network session, which outlive the synchronous submission that uses them.
		var session = unsafe (webkit_web_view_get_network_session(webView.Handle.DangerousGetHandle()));
		return unsafe (webkit_network_session_get_cookie_manager(session));
	}

	static Task AddCookieAsync(IntPtr manager, Uri uri, Cookie cookie)
	{
		var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var domain = string.IsNullOrEmpty(cookie.Domain) ? uri.Host : cookie.Domain;
		var path = string.IsNullOrEmpty(cookie.Path) ? "/" : cookie.Path;
		var maxAge = -1;
		if (cookie.Expires != DateTime.MinValue)
			maxAge = (int)Math.Clamp((cookie.Expires.ToUniversalTime() - DateTime.UtcNow).TotalSeconds, 0, int.MaxValue);

		var name = Marshal.StringToCoTaskMemUTF8(cookie.Name);
		var value = Marshal.StringToCoTaskMemUTF8(cookie.Value);
		var domainUtf8 = Marshal.StringToCoTaskMemUTF8(domain);
		var pathUtf8 = Marshal.StringToCoTaskMemUTF8(path);
		var soupCookie = IntPtr.Zero;
		var state = GCHandle.Alloc(completion);
		try
		{
			// SAFETY: soup_cookie_new copies its UTF-8 arguments and returns an owned cookie that is
			// freed below. WebKit copies the cookie before add_cookie returns; the static callback
			// releases the allocated GCHandle.
			unsafe
			{
				soupCookie = soup_cookie_new(name, value, domainUtf8, pathUtf8, maxAge);
				soup_cookie_set_secure(soupCookie, cookie.Secure ? 1 : 0);
				soup_cookie_set_http_only(soupCookie, cookie.HttpOnly ? 1 : 0);
				webkit_cookie_manager_add_cookie(manager, soupCookie, IntPtr.Zero, &OnAddedCookie, GCHandle.ToIntPtr(state));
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
			// SAFETY: Each allocation and the owned cookie are released exactly once.
			unsafe
			{
				if (soupCookie != IntPtr.Zero)
					soup_cookie_free(soupCookie);
				Marshal.FreeCoTaskMem(name);
				Marshal.FreeCoTaskMem(value);
				Marshal.FreeCoTaskMem(domainUtf8);
				Marshal.FreeCoTaskMem(pathUtf8);
			}
		}

		return completion.Task;
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	static void OnAddedCookie(IntPtr sourceObject, IntPtr result, IntPtr userData)
	{
		// SAFETY: This is the unmodified handle allocated for this one-shot callback.
		var state = unsafe (GCHandle.FromIntPtr(userData));
		var completion = (TaskCompletionSource)state.Target!;
		// SAFETY: The callback owns the handle and releases it exactly once.
		unsafe
		{
			state.Free();
		}

		IntPtr error = IntPtr.Zero;
		// SAFETY: WebKit supplies a live source/result pair to this callback and writes at most
		// one GError pointer to the initialized stack local.
		if (unsafe (webkit_cookie_manager_add_cookie_finish(sourceObject, result, &error)) != 0)
			completion.TrySetResult();
		else
			completion.TrySetException(new InvalidOperationException(ConsumeError(error, "Adding a WebKit cookie failed.")));
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	static void OnGotCookies(IntPtr sourceObject, IntPtr result, IntPtr userData)
	{
		// SAFETY: This is the unmodified handle allocated for this one-shot callback.
		var state = unsafe (GCHandle.FromIntPtr(userData));
		var completion = (TaskCompletionSource<IReadOnlyList<Cookie>>)state.Target!;
		// SAFETY: The callback owns the handle and releases it exactly once.
		unsafe
		{
			state.Free();
		}

		try
		{
			IntPtr error = IntPtr.Zero;
			// SAFETY: WebKit supplies a live source/result pair to this callback and writes at most
			// one GError pointer to the initialized stack local.
			var list = unsafe (webkit_cookie_manager_get_cookies_finish(sourceObject, result, &error));
			if (list == IntPtr.Zero && error != IntPtr.Zero)
			{
				completion.TrySetException(new InvalidOperationException(ConsumeError(error, "Reading WebKit cookies failed.")));
				return;
			}

			var cookies = new List<Cookie>();
			try
			{
				// SAFETY: The transfer-full GList and each SoupCookie remain owned until the finally
				// block; the string getters return transfer-none strings owned by the live cookie.
				unsafe
				{
					for (var node = (GList*)list; node is not null; node = node->Next)
					{
						var soupCookie = node->Data;
						cookies.Add(new Cookie(
							Marshal.PtrToStringUTF8(soup_cookie_get_name(soupCookie)) ?? string.Empty,
							Marshal.PtrToStringUTF8(soup_cookie_get_value(soupCookie)) ?? string.Empty,
							Marshal.PtrToStringUTF8(soup_cookie_get_path(soupCookie)) ?? "/",
							Marshal.PtrToStringUTF8(soup_cookie_get_domain(soupCookie)) ?? string.Empty));
					}
				}
			}
			finally
			{
				// SAFETY: Release each owned cookie and the list exactly once.
				unsafe
				{
					for (var node = (GList*)list; node is not null; node = node->Next)
						soup_cookie_free(node->Data);
					g_list_free(list);
				}
			}

			completion.TrySetResult(cookies);
		}
		catch (Exception ex)
		{
			completion.TrySetException(ex);
		}
	}

	static string ConsumeError(IntPtr error, string fallback)
	{
		if (error == IntPtr.Zero)
			return fallback;

		// SAFETY: The failure result supplied a live GError with the documented ABI;
		// read its message before releasing the transfer-full error exactly once.
		var message = unsafe (Marshal.PtrToStringUTF8(((GError*)error)->Message)) ?? fallback;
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

	[StructLayout(LayoutKind.Sequential)]
	struct GList
	{
		public IntPtr Data;
		public GList* Next;
		public GList* Prev;
	}

	/// <safety>Pass a live WebKit view; the returned session is owned by the view.</safety>
	[DllImport(WebKitLibrary)]
	static unsafe extern IntPtr webkit_web_view_get_network_session(IntPtr webView);

	/// <safety>Pass a live network session; the returned manager is owned by the session.</safety>
	[DllImport(WebKitLibrary)]
	static unsafe extern IntPtr webkit_network_session_get_cookie_manager(IntPtr session);

	/// <safety>Pass a live manager and cookie, and a callback and state valid until completion.</safety>
	[DllImport(WebKitLibrary)]
	static unsafe extern void webkit_cookie_manager_add_cookie(
		IntPtr manager,
		IntPtr cookie,
		IntPtr cancellable,
		delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void> callback,
		IntPtr userData);

	/// <safety>The source and result must be the live callback arguments; error must reference writable pointer storage.</safety>
	[DllImport(WebKitLibrary)]
	static unsafe extern int webkit_cookie_manager_add_cookie_finish(IntPtr manager, IntPtr result, IntPtr* error);

	/// <safety>Pass a live manager, a valid UTF-8 URI, and a callback and state valid until completion.</safety>
	[DllImport(WebKitLibrary)]
	static unsafe extern void webkit_cookie_manager_get_cookies(
		IntPtr manager,
		IntPtr uri,
		IntPtr cancellable,
		delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void> callback,
		IntPtr userData);

	/// <safety>The source and result must be the live callback arguments; error must reference writable pointer storage.
	/// Release the returned list with g_list_free and each cookie with soup_cookie_free.</safety>
	[DllImport(WebKitLibrary)]
	static unsafe extern IntPtr webkit_cookie_manager_get_cookies_finish(IntPtr manager, IntPtr result, IntPtr* error);

	/// <safety>Pass valid UTF-8 strings. Release the returned cookie with soup_cookie_free.</safety>
	[DllImport(SoupLibrary)]
	static unsafe extern IntPtr soup_cookie_new(IntPtr name, IntPtr value, IntPtr domain, IntPtr path, int maxAge);

	/// <safety>Pass a live cookie.</safety>
	[DllImport(SoupLibrary)]
	static unsafe extern void soup_cookie_set_secure(IntPtr cookie, int secure);

	/// <safety>Pass a live cookie.</safety>
	[DllImport(SoupLibrary)]
	static unsafe extern void soup_cookie_set_http_only(IntPtr cookie, int httpOnly);

	/// <safety>Pass a live cookie; the string is owned by the cookie.</safety>
	[DllImport(SoupLibrary)]
	static unsafe extern IntPtr soup_cookie_get_name(IntPtr cookie);

	/// <safety>Pass a live cookie; the string is owned by the cookie.</safety>
	[DllImport(SoupLibrary)]
	static unsafe extern IntPtr soup_cookie_get_value(IntPtr cookie);

	/// <safety>Pass a live cookie; the string is owned by the cookie.</safety>
	[DllImport(SoupLibrary)]
	static unsafe extern IntPtr soup_cookie_get_domain(IntPtr cookie);

	/// <safety>Pass a live cookie; the string is owned by the cookie.</safety>
	[DllImport(SoupLibrary)]
	static unsafe extern IntPtr soup_cookie_get_path(IntPtr cookie);

	/// <safety>Release exactly one owned cookie not previously freed.</safety>
	[DllImport(SoupLibrary)]
	static unsafe extern void soup_cookie_free(IntPtr cookie);

	/// <safety>Release exactly one owned list not previously freed.</safety>
	[DllImport(GLibLibrary)]
	static unsafe extern void g_list_free(IntPtr list);

	/// <safety>The pointer must identify an owned GError not previously freed.</safety>
	[DllImport(GLibLibrary)]
	static unsafe extern void g_error_free(IntPtr error);
}
