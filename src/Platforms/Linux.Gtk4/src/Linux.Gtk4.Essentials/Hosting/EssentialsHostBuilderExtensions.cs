using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.AppModel;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Communication;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.DataTransfer;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Devices;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Sensors;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Media;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Networking;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Storage;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Accessibility;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Authentication;

namespace Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Hosting;

public static class EssentialsHostBuilderExtensions
{
	public static MauiAppBuilder AddLinuxGtk4Essentials(this MauiAppBuilder builder)
	{
		// Tier 1 — Pure .NET
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.IAppInfo>(static _ => new LinuxAppInfo());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.IDeviceInfo>(static _ => new LinuxDeviceInfo());
		builder.Services.TryAddSingleton<Microsoft.Maui.Storage.IFileSystem>(static _ => new LinuxFileSystem());
		builder.Services.TryAddSingleton<Microsoft.Maui.Storage.IPreferences>(static _ => new LinuxPreferences());
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.IVersionTracking>(static _ => new LinuxVersionTracking());
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.ILauncher>(static _ => new LinuxLauncher());
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.IBrowser>(static _ => new LinuxBrowser());
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.IMap>(static _ => new LinuxMap());
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.Communication.IEmail>(static _ => new LinuxEmail());

		// Tier 2 — GTK4
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.DataTransfer.IClipboard>(static _ => new LinuxClipboard());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.IDeviceDisplay>(static _ => new LinuxDeviceDisplay());
		builder.Services.TryAddSingleton<Microsoft.Maui.Storage.IFilePicker>(static _ => new LinuxFilePicker());
		builder.Services.TryAddSingleton<Microsoft.Maui.Media.IMediaPicker>(static _ => new LinuxMediaPicker());
		builder.Services.TryAddSingleton<Microsoft.Maui.Media.IScreenshot>(static _ => new LinuxScreenshot());

		// Tier 3 — DBus
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.IBattery>(static _ => new LinuxBattery());
		builder.Services.TryAddSingleton<Microsoft.Maui.Networking.IConnectivity>(static _ => new LinuxConnectivity());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.Sensors.IGeolocation>(static _ => new LinuxGeolocation());
		builder.Services.TryAddSingleton<Microsoft.Maui.Media.ITextToSpeech>(static _ => new LinuxTextToSpeech());

		// Tier 4 — Best-effort
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.DataTransfer.IShare>(static _ => new LinuxShare());
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.IAppActions>(static _ => new LinuxAppActions());
		builder.Services.TryAddSingleton<Microsoft.Maui.Authentication.IWebAuthenticator>(static _ => new LinuxWebAuthenticator());

		// Tier 5 — Stubs
		builder.Services.TryAddSingleton<Microsoft.Maui.Storage.ISecureStorage>(static _ => new LinuxSecureStorage());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.IFlashlight>(static _ => new LinuxFlashlight());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.IHapticFeedback>(static _ => new LinuxHapticFeedback());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.IVibration>(static _ => new LinuxVibration());
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.Communication.IPhoneDialer>(static _ => new LinuxPhoneDialer());
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.Communication.ISms>(static _ => new LinuxSms());
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.Communication.IContacts>(static _ => new LinuxContacts());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.Sensors.IAccelerometer>(static _ => new LinuxAccelerometer());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.Sensors.IBarometer>(static _ => new LinuxBarometer());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.Sensors.ICompass>(static _ => new LinuxCompass());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.Sensors.IGyroscope>(static _ => new LinuxGyroscope());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.Sensors.IMagnetometer>(static _ => new LinuxMagnetometer());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.Sensors.IOrientationSensor>(static _ => new LinuxOrientationSensor());
		builder.Services.TryAddSingleton<Microsoft.Maui.Devices.Sensors.IGeocoding>(static _ => new LinuxGeocoding());
		builder.Services.TryAddSingleton<Microsoft.Maui.Accessibility.ISemanticScreenReader>(static _ => new LinuxSemanticScreenReader());


		return builder;
	}
}
