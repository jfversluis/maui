namespace Microsoft.Maui.DeviceTests
{
	public partial class WebViewHandlerTests
	{
		WebKit.WebView GetNativeWebView(WebViewHandler webViewHandler) =>
			webViewHandler.PlatformView;

		string GetNativeSource(WebViewHandler webViewHandler) =>
			GetNativeWebView(webViewHandler).GetUri();
	}
}
