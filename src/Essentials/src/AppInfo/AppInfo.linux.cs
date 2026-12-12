#nullable enable
using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;

namespace Microsoft.Maui.ApplicationModel
{
	class AppInfoImplementation : IAppInfo
	{
		const string GnomeInterfaceSchema = "org.gnome.desktop.interface";
		const string ColorSchemeKey = "color-scheme";

		static readonly Assembly? _launchingAssembly = Assembly.GetEntryAssembly();

		static readonly string[] SettingsApplications =
		{
			"gnome-control-center",
			"systemsettings",
			"xfce4-settings-manager",
			"cinnamon-settings",
			"mate-control-center",
			"budgie-control-center",
		};

		static string? s_initialGtkThemeName;

		public string PackageName => GetDefaultPackageName();

		internal static string GetDefaultPackageName() =>
			GetAppInfoValue("PackageName")
			?? _launchingAssembly?.GetName().Name
			?? AppDomain.CurrentDomain.FriendlyName;

		public string Name =>
			GetAppInfoValue("Name")
			?? _launchingAssembly?.GetCustomAttribute<AssemblyTitleAttribute>()?.Title
			?? _launchingAssembly?.GetName().Name
			?? string.Empty;

		public Version Version => Utils.ParseVersion(VersionString);

		public string VersionString =>
			GetAppInfoValue("Version")
			?? _launchingAssembly?.GetName().Version?.ToString()
			?? "1.0.0";

		public string BuildString =>
			GetAppInfoValue("Build")
			?? Version.Revision.ToString(CultureInfo.InvariantCulture);

		public void ShowSettingsUI()
		{
			foreach (var app in SettingsApplications)
			{
				if (!PlatformUtils.CommandExists(app))
					continue;

				try
				{
					using var process = Process.Start(new ProcessStartInfo(app) { UseShellExecute = false });
					if (process is not null)
						return;
				}
				catch
				{
				}
			}
		}

		public AppTheme RequestedTheme => GetSystemTheme();

		public AppPackagingModel PackagingModel => AppPackagingModel.Unpackaged;

		public LayoutDirection RequestedLayoutDirection =>
			CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft
				? LayoutDirection.RightToLeft
				: LayoutDirection.LeftToRight;

		static string? GetAppInfoValue(string name)
		{
			if (_launchingAssembly is null)
				return null;

			var key = "Microsoft.Maui.ApplicationModel.AppInfo." + name;
			foreach (var attr in _launchingAssembly.GetCustomAttributes<AssemblyMetadataAttribute>())
			{
				if (attr.Key == key && !string.IsNullOrEmpty(attr.Value))
					return attr.Value;
			}

			return null;
		}

		static AppTheme GetSystemTheme()
		{
			try
			{
				var source = Gio.SettingsSchemaSource.GetDefault();
				var schema = source?.Lookup(GnomeInterfaceSchema, true);
				if (schema is not null && schema.HasKey(ColorSchemeKey))
				{
					using var settings = Gio.Settings.New(GnomeInterfaceSchema);
					var scheme = settings.GetString(ColorSchemeKey);
					if (scheme == "prefer-dark")
						return AppTheme.Dark;
					if (scheme == "prefer-light")
						return AppTheme.Light;
				}
			}
			catch
			{
			}

			try
			{
				var gtkSettings = Gtk.Settings.GetDefault();
				if (gtkSettings is null)
					return AppTheme.Unspecified;

				// The app may later switch GTK's theme to apply UserAppTheme, so remember the system value
				s_initialGtkThemeName ??= gtkSettings.GtkThemeName ?? string.Empty;
				return s_initialGtkThemeName.EndsWith("-dark", StringComparison.OrdinalIgnoreCase)
					? AppTheme.Dark
					: AppTheme.Light;
			}
			catch
			{
				return AppTheme.Unspecified;
			}
		}
	}
}
