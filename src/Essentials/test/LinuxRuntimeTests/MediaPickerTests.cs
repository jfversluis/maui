using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Media;

namespace Microsoft.Maui.Essentials.LinuxRuntimeTests;

public sealed class MediaPickerTests
{
	[NativeGtkFact]
	public void GtkPickerDismissal_ReturnsNull_ButOtherGErrorsPropagate()
	{
		GLib.Module.Initialize();
		foreach (var code in new[] { Gtk.DialogError.Dismissed, Gtk.DialogError.Cancelled })
		{
			using var translatedText = GLib.Internal.NonNullableUtf8StringOwnedHandle.Create("Translated user cancellation");
			using var error = GLib.Internal.Error.NewLiteral(
				GLib.Functions.QuarkFromString("gtk-dialog-error-quark"), (int)code, translatedText);
			Assert.Null(GtkFileDialogHelper.GetResult<string>(0, error, _ => throw new InvalidOperationException()));
		}

		foreach (var domain in new[] { "gtk-dialog-error-quark", "other-error-domain" })
		{
			using var misleadingText = GLib.Internal.NonNullableUtf8StringOwnedHandle.Create("Dismissed by user");
			using var error = GLib.Internal.Error.NewLiteral(
				GLib.Functions.QuarkFromString(domain),
				domain == "gtk-dialog-error-quark" ? (int)Gtk.DialogError.Failed : (int)Gtk.DialogError.Dismissed,
				misleadingText);
			using var failure = Assert.Throws<GLib.GException>(() =>
				GtkFileDialogHelper.GetResult<string>(0, error, _ => throw new InvalidOperationException()));
			Assert.Equal("Dismissed by user", failure.Message);
		}
	}

	[Theory]
	[InlineData(0x04000001u, 0u, true)]
	[InlineData(0x01000001u, 0u, true)]
	[InlineData(0x04001000u, 0u, true)]
	[InlineData(0x04000002u, 0u, false)]
	[InlineData(0x04800000u, 0u, false)]
	[InlineData(0x00000001u, 0u, false)]
	[InlineData(0x84000001u, 0x04800000u, false)]
	[InlineData(0x84000001u, 0x04000001u, true)]
	public void V4l2Probe_RequiresPerDeviceCaptureAndIoCapabilities(
		uint capabilities, uint deviceCapabilities, bool expected) =>
		Assert.Equal(expected, V4l2DeviceProbe.HasCaptureCapability(capabilities, deviceCapabilities));

	[NativeGtkFact]
	public void V4l2Probe_RejectsMissingNodesAndNonVideoDescriptors()
	{
		Assert.False(V4l2DeviceProbe.CanCapture("/dev/no-such-maui-camera"));
		Assert.False(V4l2DeviceProbe.CanCapture("/dev/null"));
	}

	[Fact]
	public void GStreamerContractRequiresCameraCodecsAndContainer()
	{
		Assert.Equal(
			["v4l2src", "videoconvert", "jpegenc", "vp8enc", "webmmux"],
			GStreamerCapture.RequiredPluginNames);
	}

	[Fact]
	public void GStreamerPipelinesSelectV4l2DeviceWithoutSyntheticFallback()
	{
		var photo = GStreamerCapture.CreatePhotoArguments(
			"/dev/video7",
			"/capture/photo.jpg");
		var video = GStreamerCapture.CreateVideoArguments(
			"/dev/video7",
			"/capture/video.webm");

		Assert.Contains("v4l2src", photo);
		Assert.Contains("device=/dev/video7", photo);
		Assert.Contains("num-buffers=1", photo);
		Assert.Contains("v4l2src", video);
		Assert.Contains("device=/dev/video7", video);
		Assert.DoesNotContain("autovideosrc", photo);
		Assert.DoesNotContain("autovideosrc", video);
		Assert.DoesNotContain("videotestsrc", photo);
		Assert.DoesNotContain("videotestsrc", video);
	}
}
