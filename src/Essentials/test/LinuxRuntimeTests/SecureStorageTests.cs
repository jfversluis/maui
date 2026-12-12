using System.Collections.Concurrent;
using System.Text;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;

namespace Microsoft.Maui.Essentials.LinuxRuntimeTests;

public class SecureStorageTests
{
	const int MaxSecretUtf8Bytes = 8191;

	[Theory]
	[InlineData("secret\n")]
	[InlineData("secret\r\n")]
	[InlineData("secret\n\n")]
	[InlineData("")]
	public async Task Lookup_PreservesExactRedirectedOutput(string output)
	{
		using var tool = new FakeSecretTool(0, output, "");

		Assert.Equal(output, await new SecureStorageImplementation().GetAsync("token"));
	}

	[Fact]
	public async Task Lookup_ExitOneDistinguishesAbsenceFromServiceFailure()
	{
		using (new FakeSecretTool(1, "", ""))
			Assert.Null(await new SecureStorageImplementation().GetAsync("token"));

		using (new FakeSecretTool(1, "", "The name org.freedesktop.secrets was not provided"))
		{
			var error = await Assert.ThrowsAsync<InvalidOperationException>(
				() => new SecureStorageImplementation().GetAsync("token"));
			Assert.Contains("org.freedesktop.secrets", error.Message, StringComparison.Ordinal);
		}
	}

	[Fact]
	public void Clear_ExitOneDistinguishesAbsenceFromServiceFailure()
	{
		using (new FakeSecretTool(1, "", ""))
		{
			var storage = new SecureStorageImplementation();
			Assert.False(storage.Remove("token"));
			storage.RemoveAll();
		}

		using (new FakeSecretTool(1, "", "keyring locked"))
		{
			var removeError = Assert.Throws<InvalidOperationException>(
				() => new SecureStorageImplementation().Remove("token"));
			Assert.Contains("keyring locked", removeError.Message, StringComparison.Ordinal);
		}

		using (new FakeSecretTool(1, "", "D-Bus unavailable"))
		{
			var clearError = Assert.Throws<InvalidOperationException>(
				() => new SecureStorageImplementation().RemoveAll());
			Assert.Contains("D-Bus unavailable", clearError.Message, StringComparison.Ordinal);
		}
	}

	[Fact]
	public async Task Set_EnforcesSecretToolUtf8BoundaryWithoutIncludingSecret()
	{
		using var tool = new FakeSecretTool(0, "", "");
		var storage = new SecureStorageImplementation();
		var accepted = new string('\u00e9', 4095) + "a";
		var rejected = new string('\u00e9', 4096);

		Assert.Equal(MaxSecretUtf8Bytes, Encoding.UTF8.GetByteCount(accepted));
		Assert.Equal(MaxSecretUtf8Bytes + 1, Encoding.UTF8.GetByteCount(rejected));
		await storage.SetAsync("accepted", accepted);
		Assert.Equal(accepted, tool.ReadStandardInput());

		var error = await Assert.ThrowsAsync<ArgumentException>(
			() => storage.SetAsync("rejected", rejected));
		Assert.Contains(MaxSecretUtf8Bytes.ToString(), error.Message, StringComparison.Ordinal);
		Assert.DoesNotContain(rejected[..16], error.Message, StringComparison.Ordinal);
		Assert.Single(tool.ReadInvocations());
	}

	[Fact]
	public void SynchronousRemoveOperations_DoNotCaptureSingleThreadContext()
	{
		using var tool = new FakeSecretTool(0, "", "");
		var storage = new SecureStorageImplementation();
		using var context = new NonPumpingSynchronizationContext();
		using var completed = new ManualResetEventSlim();
		Exception? failure = null;
		var removed = false;
		var thread = new Thread(() =>
		{
			SynchronizationContext.SetSynchronizationContext(context);
			try
			{
				removed = storage.Remove("token");
				storage.RemoveAll();
			}
			catch (Exception ex)
			{
				failure = ex;
			}
			finally
			{
				completed.Set();
			}
		})
		{
			IsBackground = true,
		};

		thread.Start();
		var finishedWithoutPumping = completed.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
		context.Release();
		Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The storage thread did not terminate.");
		Assert.True(finishedWithoutPumping, "Synchronous secure-storage removal captured the caller context.");
		Assert.Null(failure);
		Assert.True(removed);
	}

	[Theory]
	[InlineData("get")]
	[InlineData("set")]
	[InlineData("remove")]
	[InlineData("clear")]
	public async Task MissingSecretTool_IsExplicitlyUnsupported(string operation)
	{
		using var tool = FakeSecretTool.Missing();

		var error = await Assert.ThrowsAsync<FeatureNotSupportedException>(
			() => PerformOperationAsync(new SecureStorageImplementation(), operation));
		Assert.Contains("Secure storage requires", error.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("get")]
	[InlineData("set")]
	[InlineData("remove")]
	[InlineData("clear")]
	public async Task MissingSecretService_ReportsErrorInsteadOfSuccess(string operation)
	{
		using var tool = new FakeSecretTool(1, "", "The name org.freedesktop.secrets was not provided");

		var error = await Assert.ThrowsAsync<InvalidOperationException>(
			() => PerformOperationAsync(new SecureStorageImplementation(), operation));
		Assert.Contains("org.freedesktop.secrets", error.Message, StringComparison.Ordinal);
	}

	static async Task PerformOperationAsync(ISecureStorage storage, string operation)
	{
		switch (operation)
		{
			case "get":
				await storage.GetAsync("token");
				break;
			case "set":
				await storage.SetAsync("token", "test-value");
				break;
			case "remove":
				storage.Remove("token");
				break;
			case "clear":
				storage.RemoveAll();
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(operation));
		}
	}

	/// <summary>
	/// Replaces PATH with a directory whose <c>secret-tool</c> script returns a fixed result,
	/// recording its arguments and standard input. The test assembly disables parallelization.
	/// </summary>
	sealed class FakeSecretTool : IDisposable
	{
		readonly string _directory = Path.Combine(Path.GetTempPath(), $"maui-secret-tool-{Guid.NewGuid():N}");
		readonly string? _originalPath = Environment.GetEnvironmentVariable("PATH");

		public FakeSecretTool(int exitCode, string standardOutput, string standardError)
			: this()
		{
			File.WriteAllText(Path.Combine(_directory, "stdout"), standardOutput);
			File.WriteAllText(Path.Combine(_directory, "stderr"), standardError);
			var script = Path.Combine(_directory, "secret-tool");
			File.WriteAllText(
				script,
				$$"""
				#!/bin/sh
				dir="${0%/*}"
				echo "$*" >> "$dir/invocations"
				if [ "$1" = store ]; then /bin/cat > "$dir/stdin"; fi
				/bin/cat "$dir/stdout"
				/bin/cat "$dir/stderr" >&2
				exit {{exitCode}}

				""");
			File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		}

		FakeSecretTool()
		{
			Directory.CreateDirectory(_directory);
			Environment.SetEnvironmentVariable("PATH", _directory);
		}

		public static FakeSecretTool Missing() => new();

		public string ReadStandardInput() =>
			File.ReadAllText(Path.Combine(_directory, "stdin"));

		public string[] ReadInvocations() =>
			File.ReadAllLines(Path.Combine(_directory, "invocations"));

		public void Dispose()
		{
			Environment.SetEnvironmentVariable("PATH", _originalPath);
			Directory.Delete(_directory, recursive: true);
		}
	}

	sealed class NonPumpingSynchronizationContext : SynchronizationContext, IDisposable
	{
		readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _callbacks = [];

		public override void Post(SendOrPostCallback d, object? state) =>
			_callbacks.Enqueue((d, state));

		public void Release()
		{
			while (_callbacks.TryDequeue(out var item))
				ThreadPool.QueueUserWorkItem(_ => item.Callback(item.State));
		}

		public void Dispose() => Release();
	}
}
