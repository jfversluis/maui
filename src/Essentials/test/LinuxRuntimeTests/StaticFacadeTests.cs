using Microsoft.Maui.Devices;
using Microsoft.Maui.Storage;

namespace Microsoft.Maui.Essentials.LinuxRuntimeTests;

public class StaticFacadeTests(ITestOutputHelper output)
{
	[Fact]
	public void StaticCalls_UseLinuxPlatformImplementations()
	{
		Assert.IsType<FileSystemImplementation>(FileSystem.Current);
		Assert.Equal(DeviceIdiom.Desktop, DeviceInfo.Idiom);
		Assert.Same(DeviceInfo.Current, DeviceInfo.Current);
		output.WriteLine($"FileSystem={FileSystem.Current.GetType().FullName}; DeviceInfo.Idiom={DeviceInfo.Idiom}");
	}

	[Fact]
	public void Preferences_StaticAndDefaultInstanceShareStorage()
	{
		var sharedName = $"facade-test-{Guid.NewGuid():N}";
		try
		{
			Preferences.Set("key", "static", sharedName);
			Assert.Equal("static", Preferences.Default.Get("key", "", sharedName));
			Preferences.Default.Set("key", "instance", sharedName);
			Assert.Equal("instance", Preferences.Get("key", "", sharedName));
		}
		finally
		{
			Preferences.Default.Clear(sharedName);
		}
	}
}
