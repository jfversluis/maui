using System;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Platform
{
	/// <summary>Applies the MAUI user theme to GTK and reports desktop theme changes.</summary>
	internal static class ThemeManager
	{
		static bool s_monitoring;
		static bool s_suppressNotify;
		static string? s_systemThemeName;

		internal static void SetTheme(AppTheme theme)
		{
			if (Gtk.Settings.GetDefault() is not Gtk.Settings settings)
				return;

			s_systemThemeName ??= settings.GtkThemeName ?? string.Empty;

			if (theme == AppTheme.Unspecified)
			{
				Apply(settings, s_systemThemeName, s_systemThemeName.EndsWith("-dark", StringComparison.OrdinalIgnoreCase));
				return;
			}

			var baseName = s_systemThemeName.Length == 0
				? "Adwaita"
				: s_systemThemeName.Replace("-dark", string.Empty, StringComparison.OrdinalIgnoreCase);
			var dark = theme == AppTheme.Dark;
			Apply(settings, dark ? $"{baseName}-dark" : baseName, dark);
		}

		static void Apply(Gtk.Settings settings, string themeName, bool preferDark)
		{
			s_suppressNotify = true;
			try
			{
				settings.GtkApplicationPreferDarkTheme = preferDark;
				if (themeName.Length > 0)
					settings.GtkThemeName = themeName;
			}
			finally
			{
				s_suppressNotify = false;
			}
		}

		internal static void StartMonitoring()
		{
			if (s_monitoring || Gtk.Settings.GetDefault() is not Gtk.Settings settings)
				return;

			s_monitoring = true;
			settings.OnNotify += (_, args) =>
			{
				if (s_suppressNotify)
					return;

				if (args.Pspec.GetName() is "gtk-application-prefer-dark-theme" or "gtk-theme-name")
				{
					s_systemThemeName = settings.GtkThemeName;
					IPlatformApplication.Current?.Application?.ThemeChanged();
				}
			};
		}
	}
}
