using Microsoft.AspNetCore.Components.WebView.Maui;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

public class BlazorWebViewUriTests
{
	[Theory]
	[InlineData("app://localhost/css/app.css", "app://localhost/css/app.css")]
	[InlineData("app://localhost/css/app.css?v=123", "app://localhost/css/app.css")]
	[InlineData("app://localhost/css/app.css#theme", "app://localhost/css/app.css")]
	[InlineData("app://localhost/css/app.css?v=123#theme", "app://localhost/css/app.css")]
	public void RemoveQueryAndFragment_RemovesSuffixBeforeAssetLookup(string uri, string expected)
	{
		Assert.Equal(expected, BlazorWebViewHandler.RemoveQueryAndFragment(uri));
	}
}
