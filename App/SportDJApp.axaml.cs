using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using SportDJ.App.Ioc;
using SportDJ.App.ViewModels;
using SportDJ.App.Views;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Events;
using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Interfaces;
using SportDJ.Commons.Ioc;
using SportDJ.Commons.Logging;
using SportDJ.Commons.Models.Settings;
using SportDJ.Services.OutputService;
using SportDJ.Shareds.SampleProviders.Abstractions;
using SportDJ.Shareds.ViewModelLocator;

namespace SportDJ.App;

public class SportDJApp
    : Application
{
    #region Private Fields

    private readonly Stopwatch startupWatch = new();

    private IContainerProvider? container;
    private IClassicDesktopStyleApplicationLifetime? desktop;
    private FileLog? fileLog;

    private MainView? mainWindow;

    #endregion Private Fields

    #region Public Properties

    public static bool IsSingleViewLifetime => Environment.GetCommandLineArgs()
        .Any(a => a == "--fbdev" || a == "--drm");

    #endregion Public Properties

    #region Public Methods

    public static AppBuilder BuildAvaloniaApp() => AppBuilder
        .Configure<SportDJApp>()
        .UsePlatformDetect();

    public override void Initialize()
    {
        startupWatch.Start();

        AvaloniaXamlLoader.Load(this);

        InitializeLogging();

        // The previewer only needs the styles, not the module graph
        if (Design.IsDesignMode)
        {
            return;
        }

        LogStartup("XAML loaded");

        var provider = CreateContainer();

        container = provider;

        LogStartup("Container built");

        // Views get their view models from the container, so this has to be set before the first view is created
        ViewModelWiring.Resolver = type => provider.Resolve(type);

        mainWindow = !IsSingleViewLifetime
            ? provider.Resolve<MainView>()
            : default; // For Linux Framebuffer or DRM: container.Resolve<MainControl>();

        LogStartup("MainView created");

        Modules.DefinitionsModule.Module.Initialize(provider);
        Modules.SettingsModule.Module.Initialize(provider);

        LogStartup("Modules initialized");
    }

    public override void OnFrameworkInitializationCompleted()
    {
        desktop = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;

        if (desktop != default
            && container != default)
        {
            desktop.Startup += OnStartup;
            desktop.Exit += (_, _) => fileLog?.Dispose();

            var dispatcherService = container.Resolve<IDispatcherService>();
            Task.Run(() => dispatcherService.InvokeAsync(InitializeApp));
        }

        base.OnFrameworkInitializationCompleted();
    }

    #endregion Public Methods

    #region Private Methods

    private static IContainerProvider CreateContainer()
    {
        var registry = new ContainerRegistry();

        registry.RegisterSingleton<IEventAggregator, EventAggregator>();

        // The same log, which is used by the static Log of the services
        if (Log.Current != default)
        {
            registry.RegisterSingleton(Log.Current);
        }

        registry.RegisterSingleton<MainViewModel>();

        registry.RegisterSingleton<IDialogService, Services.DialogService.Service>();
        registry.RegisterSingleton<IDispatcherService, Services.DispatcherService.Service>();
        registry.RegisterSingleton<IPanelService, Services.PanelService.Service>();
        registry.RegisterSingleton<IStorageService<Set>, Services.StorageService.Service<Set>>();
        registry.RegisterSingleton<IStorageService<Session>, Services.StorageService.Service<Session>>();
        registry.RegisterSingleton<ITrackService, Services.TrackService.Service>();
        registry.RegisterSingleton<IGridService, Services.GridService.Service>();
        registry.RegisterSingleton<IControllerService, Services.ControllerService.Service>();
        registry.RegisterSingleton<IKeyboardService, Services.KeyboardService.Service>();

        registry.Register<IPlayerService, Services.PlayerService.Service>();
        registry.Register<IStackService, Services.StackService.Service>();

        RegisterTypes<MixerType>(
            registry: registry,
            from: typeof(IMixerService),
            to: typeof(Services.MixerService.Service));

        RegisterTypes<OutputType>(
            registry: registry,
            from: typeof(IOutputService),
            to: typeof(Service));

        registry.Register<IDeviceService, Services.DeviceService.Windows.Service>();
        registry.Register<ISignalService, Services.SignalService.Windows.Service>();

        registry.Register<ISourceProvider, Shareds.SampleProviders.Windows.SourceProvider>();

        // Not named, so all of them are injected as IEnumerable<IMonitorService>
        registry.RegisterSingleton<IMonitorService, Services.MonitorService.Windows.Service>();
        registry.RegisterSingleton<IMonitorService, Services.MonitorService.Mixxx.Service>();

        RegisterDefinitionsModule(registry);

        // One instance, created at startup (see the settings module), the lazily created view picks it up
        registry.RegisterSingleton<Modules.SettingsModule.ViewModels.SettingsViewModel>();

        return registry.Build();
    }

    private static void RegisterDefinitionsModule(ContainerRegistry registry)
    {
        registry.RegisterSingleton<Modules.DefinitionsModule.Views.DefinitionsView>();
        registry.RegisterSingleton<Modules.DefinitionsModule.ViewModels.DefinitionsViewModel>();

        registry.RegisterSingleton<Modules.DefinitionsModule.Views.SettingsView>();
        registry.RegisterSingleton<Modules.DefinitionsModule.ViewModels.SettingsViewModel>();
        registry.RegisterSingleton<Modules.DefinitionsModule.Views.TabSettingsView>();
        registry.RegisterSingleton<Modules.DefinitionsModule.ViewModels.TabSettingsViewModel>();
        registry.RegisterSingleton<Modules.DefinitionsModule.Views.StackView>();
        registry.RegisterSingleton<Modules.DefinitionsModule.ViewModels.StackViewModel>();
        registry.RegisterSingleton<Modules.DefinitionsModule.Views.LayoutView>();
        registry.RegisterSingleton<Modules.DefinitionsModule.ViewModels.LayoutViewModel>();
        registry.RegisterSingleton<Modules.DefinitionsModule.Views.ControllerSettingsView>();
        registry.RegisterSingleton<Modules.DefinitionsModule.ViewModels.ControllerSettingsViewModel>();
    }

    private static void RegisterTypes<TEnum>(ContainerRegistry registry, Type from, Type to)
        where TEnum : struct, Enum
    {
        var names = Enum.GetValues<TEnum>()
            .Cast<TEnum>().Select(t => t.ToString()).ToArray();

        foreach (var name in names)
        {
            registry.RegisterSingleton(
                service: from,
                implementation: to,
                name: name);
        }
    }

    private void InitializeApp()
    {
        var provider = container;
        var lifetime = desktop;
        var window = mainWindow;

        // Only the classic desktop lifetime has a main window, which is created at startup
        if (provider == default
            || lifetime == default
            || window == default)
        {
            return;
        }

        try
        {
            var commandLinePath = Environment.GetCommandLineArgs().Length > 1
            ? Environment.GetCommandLineArgs()[1]
            : default;

            var settingsPath = commandLinePath?.StartsWith("--") == false
                ? commandLinePath
                : default;

            var mainViewModel = provider.Resolve<MainViewModel>();
            mainViewModel.Initialize(settingsPath);

            LogStartup("MainViewModel initialized");

            // The property grid of the settings pane takes seconds to build and can only be built on the UI thread.
            // Doing it before the window appears means the window is fully usable from the first moment on.
            provider.Resolve<IPanelService>().Preload<IStorageService<Session>>();

            LogStartup("Settings view preloaded");

            lifetime.MainWindow = window;

            // Without Prism nobody shows the shell, so this has to happen explicitly
            window.Show();

            LogStartup("Main window shown");

            var assemblyName = Assembly.GetExecutingAssembly().GetName().Name;
            var iconUri = $"avares://{assemblyName}/Assets/{assemblyName}.png";

            var dialogService = provider.Resolve<IDialogService>();
            dialogService.Initialize(
                window: window,
                iconUri: iconUri);

            var eventAggregator = provider.Resolve<IEventAggregator>();
            eventAggregator.GetEvent<AppInitializedEvent>().Publish();
        }
        catch (TaskCanceledException exception)
        {
            Log.Warning("The start of the app was cancelled.", exception);

            lifetime.MainWindow = default;
        }
        catch (Exception exception)
        {
            Log.Error("The start of the app failed.", exception);

            // Otherwise the exception disappears silently in the Task.Run and the app just shows nothing
            var capturedException = ExceptionDispatchInfo.Capture(exception);

            Dispatcher.UIThread.Post(() => capturedException.Throw());
        }
    }

    // The unhandled exceptions end up in the log, before the app ends or shows its error
    private void InitializeLogging()
    {
        if (fileLog == default)
        {
            fileLog = new FileLog();

            Log.Initialize(fileLog);

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                Log.Error("Unhandled exception.", e.ExceptionObject as Exception);

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                Log.Error("Unobserved exception of a task.", e.Exception);

                e.SetObserved();
            };

            Dispatcher.UIThread.UnhandledException += (_, e) =>
                Log.Error("Unhandled exception of the UI thread.", e.Exception);

            Log.Information("SportDJ started.");
        }
    }

    private void LogStartup(string phase)
    {
        // Trace (not Debug) also works in release builds, e.g. with DebugView
        Trace.WriteLine($"[Startup] {startupWatch.ElapsedMilliseconds,6} ms  {phase}");

        Log.Debug($"Startup {startupWatch.ElapsedMilliseconds} ms: {phase}");
    }

    private void OnStartup(object? s, ControlledApplicationLifetimeStartupEventArgs e)
    {
        Control.GotFocusEvent.AddClassHandler<TextBox>((s, _) => s.SelectAll());
        Control.DoubleTappedEvent.AddClassHandler<TextBox>((s, _) => s.SelectAll());
    }

    #endregion Private Methods
}
