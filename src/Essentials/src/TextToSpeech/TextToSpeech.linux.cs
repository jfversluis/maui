#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Media
{
	// Speaks through speech-dispatcher (spd-say) when available, falling back to espeak-ng/espeak.
	partial class TextToSpeechImplementation : ITextToSpeech
	{
		Task<IEnumerable<Locale>> PlatformGetLocalesAsync()
		{
			var culture = CultureInfo.CurrentUICulture;
			IEnumerable<Locale> locales = new[]
			{
				new Locale(culture.TwoLetterISOLanguageName, culture.Name, culture.DisplayName, culture.Name),
			};
			return Task.FromResult(locales);
		}

		async Task PlatformSpeakAsync(string text, SpeechOptions? options, CancellationToken cancelToken)
		{
			var commands = new (string Command, List<string> Arguments)[]
			{
				("spd-say", BuildSpdSayArguments(text, options)),
				("espeak-ng", BuildEspeakArguments(text, options)),
				("espeak", BuildEspeakArguments(text, options)),
			};

			foreach (var (command, arguments) in commands)
			{
				if (!PlatformUtils.CommandExists(command))
					continue;

				var startInfo = new ProcessStartInfo(command)
				{
					UseShellExecute = false,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					CreateNoWindow = true,
				};
				foreach (var argument in arguments)
					startInfo.ArgumentList.Add(argument);

				Process? process;
				try
				{
					process = Process.Start(startInfo);
				}
				catch (Win32Exception)
				{
					continue;
				}

				if (process is null)
					continue;

				using (process)
				{
					try
					{
						await process.WaitForExitAsync(cancelToken).ConfigureAwait(false);
					}
					catch (OperationCanceledException)
					{
						TryKill(process, command);
						throw;
					}

					if (process.ExitCode == 0)
						return;
				}
			}

			throw new FeatureNotSupportedException("Text-to-speech requires speech-dispatcher (spd-say) or espeak-ng to be installed.");
		}

		static void TryKill(Process process, string command)
		{
			try
			{
				if (!process.HasExited)
					process.Kill();
			}
			catch (InvalidOperationException)
			{
			}

			if (command == "spd-say")
			{
				// Killing the client does not stop speech already queued in the speech-dispatcher daemon.
				try
				{
					using var cancel = Process.Start(new ProcessStartInfo("spd-say", "--cancel") { UseShellExecute = false, CreateNoWindow = true });
				}
				catch (Win32Exception)
				{
				}
			}
		}

		static List<string> BuildSpdSayArguments(string text, SpeechOptions? options)
		{
			var arguments = new List<string> { "--wait" };

			if (options?.Pitch is float pitch)
				AddOption(arguments, "--pitch", (pitch - PitchDefault) * 100);

			if (options?.Volume is float volume)
				AddOption(arguments, "--volume", volume * 200 - 100);

			if (options?.Rate is float rate)
				AddOption(arguments, "--rate", rate >= RateDefault ? (rate - RateDefault) * 100 : (rate - RateDefault) / (RateDefault - RateMin) * 100);

			if (!string.IsNullOrEmpty(options?.Locale?.Language))
			{
				arguments.Add("--language");
				arguments.Add(options.Locale.Language);
			}

			arguments.Add("--");
			arguments.Add(text);
			return arguments;
		}

		static List<string> BuildEspeakArguments(string text, SpeechOptions? options)
		{
			var arguments = new List<string>();

			if (options?.Pitch is float pitch)
				AddOption(arguments, "-p", Math.Clamp(pitch * 50, 0, 99));

			if (options?.Volume is float volume)
				AddOption(arguments, "-a", volume * 200);

			if (options?.Rate is float rate)
				AddOption(arguments, "-s", Math.Clamp(rate * 175, 80, 450));

			if (!string.IsNullOrEmpty(options?.Locale?.Language))
			{
				arguments.Add("-v");
				arguments.Add(options.Locale.Language);
			}

			arguments.Add("--");
			arguments.Add(text);
			return arguments;
		}

		static void AddOption(List<string> arguments, string option, float value)
		{
			arguments.Add(option);
			arguments.Add(((int)Math.Round(Math.Clamp(value, -100, 450))).ToString(CultureInfo.InvariantCulture));
		}
	}
}
