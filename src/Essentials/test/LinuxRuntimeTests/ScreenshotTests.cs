using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Essentials.LinuxRuntimeTests;

public sealed class ScreenshotTests
{
	public ScreenshotTests() => GLib.Module.Initialize();

	[NativeGtkFact]
	public async Task InvokeOnMainThread_MarshalsWhenCallerDoesNotOwnGtkContext()
	{
		using var started = new ManualResetEventSlim();
		var loop = GLib.MainLoop.New(null, false);
		var loopThreadId = 0;
		var loopThread = new Thread(() =>
		{
			loopThreadId = Environment.CurrentManagedThreadId;
			GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, () =>
			{
				started.Set();
				return false;
			});
			loop.Run();
		})
		{
			IsBackground = true,
		};
		loopThread.Start();

		try
		{
			Assert.True(started.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
			Assert.False(PlatformUtils.IsMainThread);

			var captureThread = await PlatformUtils.InvokeOnMainThreadAsync(() => Environment.CurrentManagedThreadId)
				.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

			Assert.Equal(loopThreadId, captureThread);
		}
		finally
		{
			loop.Quit();
			Assert.True(loopThread.Join(TimeSpan.FromSeconds(5)));
		}
	}

	[NativeGtkFact]
	public async Task InvokeOnMainThread_ExecutesInlineForGtkOwner()
	{
		var context = GLib.Functions.MainContextDefault();
		Assert.True(context.Acquire());
		try
		{
			var callerThread = Environment.CurrentManagedThreadId;
			var task = PlatformUtils.InvokeOnMainThreadAsync(() => Environment.CurrentManagedThreadId);

			Assert.True(task.IsCompleted);
			Assert.Equal(callerThread, await task);
		}
		finally
		{
			context.Release();
		}
	}
}
