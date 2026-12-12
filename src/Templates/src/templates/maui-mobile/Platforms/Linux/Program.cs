namespace MauiApp._1;

public class Program : MauiGtkApplication
{
	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

	// This is the main entry point of the application.
	static int Main(string[] args) => new Program().Run(args);
}
