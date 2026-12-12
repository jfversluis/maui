using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;

namespace Microsoft.Maui.Essentials.LinuxRuntimeTests;

public class FileSystemDirectoryTests(ITestOutputHelper output)
{
	[Theory]
	[InlineData(false, false)]
	[InlineData(false, true)]
	[InlineData(true, false)]
	[InlineData(true, true)]
	public void Directory_Missing_CanImmediatelyWriteAndRead(bool cache, bool useXdg)
	{
		WithIsolatedRoots(cache, useXdg, (fileSystem, expected) =>
		{
			Assert.False(Directory.Exists(expected));
			var path = GetDirectory(fileSystem, cache);
			Assert.Equal(expected, path);

			// This is the caller's first operation after reading the property.
			var file = Path.Combine(path, "pick.jpg");
			File.WriteAllBytes(file, [1, 2, 3]);
			Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(file));
			Assert.True(Directory.Exists(path));
			Assert.Equal(path, GetDirectory(fileSystem, cache));
			Assert.Equal(path, GetDirectory(new FileSystemImplementation(), cache));
			Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(file));
		});
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(false, true)]
	[InlineData(true, false)]
	[InlineData(true, true)]
	public void Directory_AlreadyExists_PreservesContents(bool cache, bool useXdg)
	{
		WithIsolatedRoots(cache, useXdg, (fileSystem, expected) =>
		{
			Directory.CreateDirectory(expected);
			var file = Path.Combine(expected, "existing.txt");
			File.WriteAllText(file, "keep this content");

			Assert.Equal(expected, GetDirectory(fileSystem, cache));
			Assert.Equal(expected, GetDirectory(fileSystem, cache));
			Assert.Equal("keep this content", File.ReadAllText(file));
		});
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(false, true)]
	[InlineData(true, false)]
	[InlineData(true, true)]
	public void Directory_PathIsAFile_PropagatesIOException(bool cache, bool useXdg)
	{
		WithIsolatedRoots(cache, useXdg, (fileSystem, expected) =>
		{
			Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
			File.WriteAllText(expected, "do not replace");

			Assert.Throws<IOException>(() => GetDirectory(fileSystem, cache));
			Assert.Equal("do not replace", File.ReadAllText(expected));
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Directory_XdgChanges_ResolvesCurrentPathOnSameInstance(bool cache)
	{
		WithIsolatedRoots(cache, useXdg: true, (fileSystem, expected) =>
		{
			var appName = Path.GetFileName(expected);
			Assert.Equal(expected, GetDirectory(fileSystem, cache));
			var originalFile = Path.Combine(expected, "original.txt");
			File.WriteAllText(originalFile, "keep this content");

			var variable = cache ? "XDG_CACHE_HOME" : "XDG_DATA_HOME";
			var changedRoot = Path.Combine(Path.GetDirectoryName(expected)!, "changed");
			Environment.SetEnvironmentVariable(variable, changedRoot);
			var changedPath = Path.Combine(changedRoot, appName);
			Assert.Equal(changedPath, GetDirectory(fileSystem, cache));
			var changedFile = Path.Combine(changedPath, "changed.txt");
			File.WriteAllText(changedFile, "new location");
			Assert.Equal("new location", File.ReadAllText(changedFile));

			var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			var fallbackRoot = cache ? Path.Combine(home, ".cache") : Path.Combine(home, ".local", "share");
			var fallbackPath = Path.Combine(fallbackRoot, appName);
			foreach (var emptyValue in new string?[] { null, "" })
			{
				Environment.SetEnvironmentVariable(variable, emptyValue);
				Assert.Equal(fallbackPath, GetDirectory(fileSystem, cache));
				var fallbackFile = Path.Combine(fallbackPath, "fallback.txt");
				File.WriteAllText(fallbackFile, "fallback location");
				Assert.Equal("fallback location", File.ReadAllText(fallbackFile));
			}
			Assert.Equal("keep this content", File.ReadAllText(originalFile));
		});
	}

	static string GetDirectory(IFileSystem fileSystem, bool cache)
		=> cache ? fileSystem.CacheDirectory : fileSystem.AppDataDirectory;

	// The application name is fixed by the test entry assembly, so HOME and the XDG roots are
	// redirected to a GUID-owned directory instead; the user's storage roots are never touched.
	void WithIsolatedRoots(bool cache, bool useXdg, Action<IFileSystem, string> action)
	{
		var originalHome = Environment.GetEnvironmentVariable("HOME");
		var originalCache = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
		var originalData = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
		var root = Path.Combine(Path.GetTempPath(), $"essentials-filesystem-{Guid.NewGuid():N}");
		try
		{
			Assert.False(Path.Exists(root));
			var home = Path.Combine(root, "home");
			// GetFolderPath returns an empty string for a HOME that does not exist.
			Directory.CreateDirectory(home);
			Environment.SetEnvironmentVariable("HOME", home);
			Environment.SetEnvironmentVariable("XDG_CACHE_HOME", useXdg ? Path.Combine(root, "cache") : null);
			Environment.SetEnvironmentVariable("XDG_DATA_HOME", useXdg ? Path.Combine(root, "data") : null);
			Assert.Equal(home, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

			var dataRoot = useXdg ? Path.Combine(root, "data") : Path.Combine(home, ".local", "share");
			var cacheRoot = useXdg ? Path.Combine(root, "cache") : Path.Combine(home, ".cache");
			var appName = AppInfoImplementation.GetDefaultPackageName();
			var expected = Path.Combine(cache ? cacheRoot : dataRoot, appName);
			output.WriteLine($"Expected directory: {expected}");
			action(new FileSystemImplementation(), expected);
		}
		finally
		{
			Environment.SetEnvironmentVariable("HOME", originalHome);
			Environment.SetEnvironmentVariable("XDG_CACHE_HOME", originalCache);
			Environment.SetEnvironmentVariable("XDG_DATA_HOME", originalData);
			if (Directory.Exists(root))
				Directory.Delete(root, recursive: true);
		}
	}
}
