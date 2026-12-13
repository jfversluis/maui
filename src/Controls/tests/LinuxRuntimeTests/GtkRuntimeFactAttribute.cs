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

// Every test that touches GTK or builds a MauiApp must join this collection. GLib's default main
// context and GTK's GL texture downloads are process-wide, and MauiAppBuilder.UseMauiApp remaps
// static handler mappers, so none of this can run in parallel with other tests.
[CollectionDefinition("GTK runtime", DisableParallelization = true)]
public sealed class GtkRuntimeCollection;
