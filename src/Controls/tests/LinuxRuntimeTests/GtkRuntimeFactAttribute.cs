using System.Runtime.CompilerServices;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

internal sealed class GtkRuntimeFactAttribute : FactAttribute
{
	public GtkRuntimeFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = 0)
		: base(sourceFilePath, sourceLineNumber)
	{
		Skip = GtkRuntimeTestEnvironment.SkipReason;
	}
}

internal sealed class GtkRuntimeTheoryAttribute : TheoryAttribute
{
	public GtkRuntimeTheoryAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = 0)
		: base(sourceFilePath, sourceLineNumber)
	{
		Skip = GtkRuntimeTestEnvironment.SkipReason;
	}
}

static class GtkRuntimeTestEnvironment
{
	public static string? SkipReason =>
		OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("RUN_GTK_RUNTIME_TESTS") == "1"
			? null
			: "Requires Linux, GTK 4.12+, a display, and RUN_GTK_RUNTIME_TESTS=1.";
}

[CollectionDefinition("GTK runtime", DisableParallelization = true)]
public sealed class GtkRuntimeCollection;

// MauiAppBuilder.UseMauiApp remaps static handler mappers, which is not thread-safe,
// so tests that build a MauiApp must not run in parallel with each other.
[CollectionDefinition("MAUI app builder", DisableParallelization = true)]
public sealed class MauiAppBuilderCollection;
