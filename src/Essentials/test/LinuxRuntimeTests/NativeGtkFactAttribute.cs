using System.Runtime.CompilerServices;

namespace Microsoft.Maui.Essentials.LinuxRuntimeTests;

public sealed class NativeGtkFactAttribute : FactAttribute
{
	public NativeGtkFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = 0)
		: base(sourceFilePath, sourceLineNumber)
	{
		if (Environment.GetEnvironmentVariable("ESSENTIALS_NATIVE_GTK") != "1")
			Skip = "Requires a real GTK display: run with ESSENTIALS_NATIVE_GTK=1 under WSLg or xvfb-run.";
	}
}
