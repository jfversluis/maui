#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Storage
{
	// Stores secrets in the freedesktop.org Secret Service through libsecret's secret-tool client.
	// Values are passed through standard input and never appear in command-line arguments.
	partial class SecureStorageImplementation : ISecureStorage
	{
		const string SecretToolExecutable = "secret-tool";
		const string ApplicationAttribute = "application";
		const string KeyAttribute = "key";
		const int MaxSecretUtf8Bytes = 8191;

		static string ApplicationId => GetDefaultPackageName();

		async Task<string?> PlatformGetAsync(string key)
		{
			var result = await RunAsync(["lookup", ApplicationAttribute, ApplicationId, KeyAttribute, EncodeKey(key)]).ConfigureAwait(false);
			return result.ExitCode switch
			{
				0 => result.StandardOutput,
				1 when result.StandardError.Length == 0 => null,
				_ => throw CreateServiceException("read", result),
			};
		}

		async Task PlatformSetAsync(string key, string data)
		{
			if (Encoding.UTF8.GetByteCount(data) > MaxSecretUtf8Bytes)
				throw new ArgumentException($"Secure storage values must be at most {MaxSecretUtf8Bytes} UTF-8 bytes because secret-tool truncates larger standard input.", nameof(data));

			var result = await RunAsync(
				["store", $"--label=.NET MAUI secure storage ({ApplicationId})", ApplicationAttribute, ApplicationId, KeyAttribute, EncodeKey(key)],
				data).ConfigureAwait(false);

			if (result.ExitCode != 0)
				throw CreateServiceException("write", result);
		}

		bool PlatformRemove(string key)
		{
			var result = RunAsync(["clear", ApplicationAttribute, ApplicationId, KeyAttribute, EncodeKey(key)]).GetAwaiter().GetResult();
			return result.ExitCode switch
			{
				0 => true,
				1 when result.StandardError.Length == 0 => false,
				_ => throw CreateServiceException("remove", result),
			};
		}

		void PlatformRemoveAll()
		{
			var result = RunAsync(["clear", ApplicationAttribute, ApplicationId]).GetAwaiter().GetResult();
			if (result.ExitCode != 0 && (result.ExitCode != 1 || result.StandardError.Length != 0))
				throw CreateServiceException("clear", result);
		}

		static string EncodeKey(string key) =>
			Convert.ToBase64String(Encoding.UTF8.GetBytes(key));

		static InvalidOperationException CreateServiceException(string operation, SecretToolResult result)
		{
			var detail = string.IsNullOrWhiteSpace(result.StandardError)
				? $"secret-tool exited with code {result.ExitCode}"
				: result.StandardError.Trim();
			return new InvalidOperationException($"Unable to {operation} secure storage through the Secret Service: {detail}.");
		}

		static async Task<SecretToolResult> RunAsync(IReadOnlyList<string> arguments, string? standardInput = null)
		{
			var startInfo = new ProcessStartInfo(SecretToolExecutable)
			{
				UseShellExecute = false,
				RedirectStandardInput = standardInput is not null,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true,
			};
			foreach (var argument in arguments)
				startInfo.ArgumentList.Add(argument);

			Process process;
			try
			{
				process = Process.Start(startInfo)
					?? throw new FeatureNotSupportedException("The Secret Service client could not be started.");
			}
			catch (Win32Exception ex)
			{
				throw new FeatureNotSupportedException("Secure storage requires libsecret's 'secret-tool' command and a freedesktop.org Secret Service provider.", ex);
			}

			using (process)
			{
				if (standardInput is not null)
				{
					await process.StandardInput.WriteAsync(standardInput).ConfigureAwait(false);
					await process.StandardInput.FlushAsync().ConfigureAwait(false);
					process.StandardInput.Close();
				}

				var standardOutputTask = process.StandardOutput.ReadToEndAsync();
				var standardErrorTask = process.StandardError.ReadToEndAsync();
				await process.WaitForExitAsync().ConfigureAwait(false);

				return new SecretToolResult(
					process.ExitCode,
					await standardOutputTask.ConfigureAwait(false),
					await standardErrorTask.ConfigureAwait(false));
			}
		}

		readonly record struct SecretToolResult(int ExitCode, string StandardOutput, string StandardError);
	}
}
