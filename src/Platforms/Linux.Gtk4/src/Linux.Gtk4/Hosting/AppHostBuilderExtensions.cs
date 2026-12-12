using System.Diagnostics.CodeAnalysis;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Maui;
using Microsoft.Maui.Animations;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Controls.Platform;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platforms.Linux.Gtk4.Graphics;
using Microsoft.Maui.Platforms.Linux.Gtk4.Handlers;
using Microsoft.Maui.Platforms.Linux.Gtk4.Platform;

namespace Microsoft.Maui.Platforms.Linux.Gtk4.Hosting;

public static partial class AppHostBuilderExtensions
{
	public static MauiAppBuilder UseMauiAppLinuxGtk4<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TApp>(
		this MauiAppBuilder builder)
		where TApp : class, IApplication
	{
		builder.UseMauiApp<TApp>();
		builder.SetupDefaults();
		return builder;
	}

	static IMauiHandlersCollection AddMauiControlsHandlers(this IMauiHandlersCollection handlersCollection)
	{
		handlersCollection.AddHandler<Application>(static _ => new ApplicationHandler());
		handlersCollection.AddHandler<Microsoft.Maui.Controls.Window>(static _ => new WindowHandler());
		handlersCollection.AddHandler<ContentPage>(static _ => new PageHandler());
		handlersCollection.AddHandler<Layout>(static _ => new LayoutHandler());
		handlersCollection.AddHandler<ContentView>(static _ => new ContentViewHandler());
		handlersCollection.AddHandler<IContentView>(static _ => new ContentViewHandler());
		handlersCollection.AddHandler<Label>(static _ => new LabelHandler());
		handlersCollection.AddHandler<Button>(static _ => new ButtonHandler());
		handlersCollection.AddHandler<Entry>(static _ => new EntryHandler());
		handlersCollection.AddHandler<Editor>(static _ => new EditorHandler());
		handlersCollection.AddHandler<CheckBox>(static _ => new CheckBoxHandler());
		handlersCollection.AddHandler<Switch>(static _ => new SwitchHandler());
		handlersCollection.AddHandler<Slider>(static _ => new SliderHandler());
		handlersCollection.AddHandler<ProgressBar>(static _ => new ProgressBarHandler());
		handlersCollection.AddHandler<ActivityIndicator>(static _ => new ActivityIndicatorHandler());
		handlersCollection.AddHandler<Image>(static _ => new ImageHandler());
		handlersCollection.AddHandler<Picker>(static _ => new PickerHandler());
		handlersCollection.AddHandler<DatePicker>(static _ => new DatePickerHandler());
		handlersCollection.AddHandler<TimePicker>(static _ => new TimePickerHandler());
		handlersCollection.AddHandler<Stepper>(static _ => new StepperHandler());
		handlersCollection.AddHandler<RadioButton>(static _ => new RadioButtonHandler());
		handlersCollection.AddHandler<SearchBar>(static _ => new SearchBarHandler());
		handlersCollection.AddHandler<ScrollView>(static _ => new ScrollViewHandler());
		handlersCollection.AddHandler<Border>(static _ => new BorderHandler());
#pragma warning disable CS0618
		handlersCollection.AddHandler<Frame>(static _ => new FrameHandler());
#pragma warning restore CS0618
		handlersCollection.AddHandler<ImageButton>(static _ => new ImageButtonHandler());
		handlersCollection.AddHandler<WebView>(static _ => new WebViewHandler());
		handlersCollection.AddHandler<NavigationPage>(static _ => new NavigationPageHandler());
		handlersCollection.AddHandler<TabbedPage>(static _ => new TabbedPageHandler());
		handlersCollection.AddHandler<FlyoutPage>(static _ => new FlyoutPageHandler());
		handlersCollection.AddHandler<Shell>(static _ => new ShellHandler());

		handlersCollection.AddHandler<CollectionView>(static _ => new CollectionViewHandler());
#pragma warning disable CS0618
		handlersCollection.AddHandler<ListView>(static _ => new ListViewHandler());
		handlersCollection.AddHandler<TableView>(static _ => new TableViewHandler());
#pragma warning restore CS0618
		handlersCollection.AddHandler<GraphicsView>(static _ => new GraphicsViewHandler());
		handlersCollection.AddHandler<RefreshView>(static _ => new RefreshViewHandler());
		handlersCollection.AddHandler<SwipeView>(static _ => new SwipeViewHandler());
		handlersCollection.AddHandler<CarouselView>(static _ => new CarouselViewHandler());
		handlersCollection.AddHandler<IndicatorView>(static _ => new IndicatorViewHandler());

		// BoxView / Shapes
		// Register each shape type individually for reliable handler resolution.
#pragma warning disable CS0618
		handlersCollection.AddHandler<BoxView>(static _ => new BoxViewHandler());
#pragma warning restore CS0618
		handlersCollection.AddHandler<Microsoft.Maui.Controls.Shapes.Rectangle>(static _ => new ShapeViewHandler());
		handlersCollection.AddHandler<Microsoft.Maui.Controls.Shapes.Ellipse>(static _ => new ShapeViewHandler());
		handlersCollection.AddHandler<Microsoft.Maui.Controls.Shapes.Line>(static _ => new ShapeViewHandler());
		handlersCollection.AddHandler<Microsoft.Maui.Controls.Shapes.Polyline>(static _ => new ShapeViewHandler());
		handlersCollection.AddHandler<Microsoft.Maui.Controls.Shapes.Polygon>(static _ => new ShapeViewHandler());
		handlersCollection.AddHandler<Microsoft.Maui.Controls.Shapes.Path>(static _ => new ShapeViewHandler());

		return handlersCollection;
	}

	static MauiAppBuilder SetupDefaults(this MauiAppBuilder builder)
	{
		builder.Services.TryAddSingleton<Microsoft.Maui.ApplicationModel.IAppInfo>(static _ => new GtkAppInfoImplementation());

		builder.Services.AddSingleton<IDispatcherProvider>(svc => new GtkDispatcherProvider());

		// Register GTK alert/dialog handler for DisplayAlert/ActionSheet/Prompt
		GtkAlertManager.Register(builder.Services);
#if NET11_0_OR_GREATER
		builder.Services.AddSingleton<IGesturePlatformManagerFactory, GtkGesturePlatformManagerFactory>();
		builder.Services.AddSingleton<IModalNavigationPlatformFactory, GtkModalNavigationPlatformFactory>();
#endif

		builder.Services.AddScoped(svc =>
		{
			var provider = svc.GetRequiredService<IDispatcherProvider>();
			if (DispatcherProvider.SetCurrent(provider))
				svc.GetService<ILogger<Dispatcher>>()?.LogWarning("Replaced an existing DispatcherProvider.");

			return Dispatcher.GetForCurrentThread()!;
		});

		builder.Services.RemoveAll<IFontRegistrar>();
		builder.Services.RemoveAll<IFontManager>();
		builder.Services.RemoveAll<IEmbeddedFontLoader>();

		builder.Services.AddSingleton<IEmbeddedFontLoader>(svc =>
			new FileSystemEmbeddedFontLoader(Path.Combine(Path.GetTempPath(), "maui-gtk4-font-cache"), svc));
		builder.Services.AddSingleton<GtkFontRegistrar>();
		builder.Services.AddSingleton<IGtkFontRegistry>(svc => svc.GetRequiredService<GtkFontRegistrar>());
		builder.Services.AddSingleton<IFontRegistrar>(svc => svc.GetRequiredService<GtkFontRegistrar>());
		builder.Services.AddSingleton<GtkFontManager>();
		builder.Services.AddSingleton<IGtkFontManager>(svc => svc.GetRequiredService<GtkFontManager>());
		builder.Services.AddSingleton<IFontManager>(svc => svc.GetRequiredService<GtkFontManager>());

		// Animation ticker — drives all MAUI animations (TranslateTo, FadeTo, etc.)
		// Must RemoveAll first to override MAUI's default Ticker registration.
		builder.Services.RemoveAll<ITicker>();
		builder.Services.AddSingleton<ITicker>(svc => new GtkPlatformTicker());

		// Named font sizes (FontSize="Title", etc.)
#pragma warning disable CS0612 // IFontNamedSizeService is obsolete but still needed for compatibility
		Microsoft.Maui.Controls.DependencyService.Register<Microsoft.Maui.Controls.Internals.IFontNamedSizeService, GtkFontNamedSizeService>();
#pragma warning restore CS0612

		// Graphics platform services
		builder.Services.AddSingleton<IStringSizeService, CairoStringSizeService>();
		builder.Services.AddSingleton<IBitmapExportService, CairoBitmapExportService>();
		builder.Services.AddSingleton<IImageLoadingService, CairoImageLoadingService>();

		builder.ConfigureMauiHandlers(handlers =>
		{
			handlers.AddMauiControlsHandlers();
		});

		return builder;
	}
}
