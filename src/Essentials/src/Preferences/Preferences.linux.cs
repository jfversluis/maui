#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Maui.ApplicationModel;

using PreferencesDictionary = System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentDictionary<string, string>>;
using ShareNameDictionary = System.Collections.Concurrent.ConcurrentDictionary<string, string>;

namespace Microsoft.Maui.Storage
{
	class PreferencesImplementation : IPreferences
	{
		static readonly string AppPreferencesPath = Path.Combine(
			PlatformUtils.GetXdgDirectory("XDG_CONFIG_HOME", ".config"),
			AppInfoImplementation.GetDefaultPackageName(),
			"preferences.json");

		readonly PreferencesDictionary preferences = new();
		readonly object saveLock = new();

		public PreferencesImplementation()
		{
			Load();

			preferences.GetOrAdd(string.Empty, _ => new ShareNameDictionary());
		}

		public bool ContainsKey(string key, string? sharedName)
		{
			if (preferences.TryGetValue(CleanSharedName(sharedName), out var inner))
				return inner.ContainsKey(key);

			return false;
		}

		public void Remove(string key, string? sharedName)
		{
			if (preferences.TryGetValue(CleanSharedName(sharedName), out var inner))
			{
				inner.TryRemove(key, out _);
				Save();
			}
		}

		public void Clear(string? sharedName)
		{
			if (preferences.TryGetValue(CleanSharedName(sharedName), out var inner))
			{
				inner.Clear();
				Save();
			}
		}

		public void Set<T>(string key, T value, string? sharedName)
		{
			if (typeof(T).IsEnum)
			{
				Set(key, Preferences.EnumToInt64(value), sharedName);
				return;
			}

			Preferences.CheckIsSupportedType<T>();

			var inner = preferences.GetOrAdd(CleanSharedName(sharedName), _ => new ShareNameDictionary());

			if (value is null)
				inner.TryRemove(key, out _);
			else if (value is DateTime dt)
				inner[key] = dt.ToBinary().ToString(CultureInfo.InvariantCulture);
			else if (value is DateTimeOffset dto)
				inner[key] = dto.ToString("O", CultureInfo.InvariantCulture);
			else
				inner[key] = string.Format(CultureInfo.InvariantCulture, "{0}", value);

			Save();
		}

		public T Get<T>(string key, T defaultValue, string? sharedName)
		{
			if (typeof(T).IsEnum)
				return (T)Enum.ToObject(typeof(T), Get(key, Preferences.EnumToInt64(defaultValue), sharedName));

			if (preferences.TryGetValue(CleanSharedName(sharedName), out var inner) &&
				inner.TryGetValue(key, out var value) && value is not null)
			{
				if (defaultValue is DateTime)
				{
					if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var binary))
						return (T)(object)DateTime.FromBinary(binary);
				}
				else if (defaultValue is DateTimeOffset)
				{
					if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateTimeOffset))
						return (T)(object)dateTimeOffset;
				}
				else
				{
					try
					{
						return (T)Convert.ChangeType(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T), CultureInfo.InvariantCulture);
					}
					catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
					{
					}
				}
			}

			return defaultValue;
		}

		void Load()
		{
			if (!File.Exists(AppPreferencesPath))
				return;

			try
			{
				using var stream = File.OpenRead(AppPreferencesPath);
				var readPreferences = JsonSerializer.Deserialize(stream, LinuxPreferencesJsonSerializerContext.Default.PreferencesDictionary);
				if (readPreferences is null)
					return;

				preferences.Clear();
				foreach (var pair in readPreferences)
					preferences.TryAdd(pair.Key, pair.Value);
			}
			catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
			{
			}
		}

		void Save()
		{
			lock (saveLock)
			{
				var directory = Path.GetDirectoryName(AppPreferencesPath)!;
				Directory.CreateDirectory(directory);

				var temporaryPath = AppPreferencesPath + ".tmp";
				using (var stream = new FileStream(temporaryPath, new FileStreamOptions
				{
					Mode = FileMode.Create,
					Access = FileAccess.Write,
					UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
				}))
				{
					JsonSerializer.Serialize(stream, preferences, LinuxPreferencesJsonSerializerContext.Default.PreferencesDictionary);
				}

				File.Move(temporaryPath, AppPreferencesPath, overwrite: true);
			}
		}

		static string CleanSharedName(string? sharedName) =>
			string.IsNullOrEmpty(sharedName) ? string.Empty : sharedName;
	}

	[JsonSerializable(typeof(PreferencesDictionary), TypeInfoPropertyName = "PreferencesDictionary")]
	partial class LinuxPreferencesJsonSerializerContext : JsonSerializerContext
	{
	}
}
