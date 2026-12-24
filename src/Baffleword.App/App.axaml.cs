// <copyright file="App.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App;

using System.Globalization;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Baffleword.Audio;
using Baffleword.Core.Achievements;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Data;
using Baffleword.Data.Repositories;
using Baffleword.Fx;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;

/// <summary>
/// Application entry point and DI container configuration.
/// </summary>
public sealed partial class App : Application
{
    // The splash logo's decoded width: crisp at the splash's size on a 4K screen, without decoding the full painting.
    private const int SplashLogoWidth = 1280;

    private ServiceProvider? _serviceProvider;

    /// <summary>
    /// Gets the DI service provider.
    /// </summary>
    public IServiceProvider? Services => _serviceProvider;

    /// <inheritdoc/>
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);

        // A dropdown or a tooltip opens in a window of its own, which smooths its text as the main window does.
        Visual.IsVisibleProperty.Changed.AddClassHandler<PopupRoot>(
            static (popup, _) => TextOptions.SetTextRenderingMode(popup, TextRenderingMode.Antialias));
    }

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        ConfigureLogging();

        ServiceCollection services = [];
        ConfigureServices(services, this, AppPaths.GetDatabasePath());
        _serviceProvider = services.BuildServiceProvider();

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                Log.Fatal(ex, "Unhandled domain exception");
            }
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "Unobserved task exception");
            args.SetObserved();
        };

        // The main window isn't handed to the lifetime here, so it doesn't show before start-up has read the player's
        // theme and display settings: start-up shows it, once, already in their theme, mode and size.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Exit += (_, _) => OnDesktopExit();
            _ = InitializeAsync(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Registers the game and local persistence for the selected database.</summary>
    /// <param name="services">The desktop service collection.</param>
    /// <param name="application">The Avalonia application that owns look and display resources.</param>
    /// <param name="dbPath">The selected local profile database.</param>
    internal static void ConfigureServices(IServiceCollection services, Application application, string dbPath)
    {
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddSerilog(dispose: true);
        });

        Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
        string connectionString = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = dbPath }.ToString();

        services.AddSingleton<BafflewordDatabase>(sp =>
            new BafflewordDatabase(connectionString, sp.GetRequiredService<ILogger<BafflewordDatabase>>()));
        services.AddSingleton<IBafflewordDatabase>(sp => sp.GetRequiredService<BafflewordDatabase>());

        // High scores are kept per setup: the core's per-table port runs on the SQLite repository's keyed API.
        services.AddSingleton<HighScoreRepository>();
        services.AddSingleton<MathHistory>();
        services.AddSingleton<Services.MathAwards>();
        services.AddSingleton<Core.Numeracy.MathBoardFactory>();
        services.AddSingleton<IHighScoreTableRepository, Services.HighScoreTableRepository>();
        services.AddSingleton<IAchievementRepository, AchievementRepository>();
        services.AddSingleton<ISettingsRepository, SettingsRepository>();
        services.AddSingleton<IStatisticsRepository, StatisticsRepository>();
        services.AddSingleton<Core.Daily.IDailyRepository, DailyRepository>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(sp =>
        {
            Uri endpoint = Baffleword.App.Services.Online.OnlineService.Endpoint();
            return new Services.Online.OnlineService(endpoint, new Services.Online.OnlineVault(endpoint, AppPaths.GetApplicationDataDirectory()), sp.GetRequiredService<TimeProvider>());
        });

        services.AddSingleton<WordListLoader>();
        services.AddSingleton<IDictionaryProvider, TrieDictionaryProvider>();
        services.AddSingleton<IBoardGenerator, BoardGenerator>();
        services.AddSingleton<IWordValidator, WordValidator>();
        services.AddSingleton<IBoardSolver, BoardSolver>();
        services.AddSingleton<IScoringService, ScoringService>();
        services.AddSingleton<IGameEngine, GameEngine>();
        services.AddSingleton<Core.Hints.IHintService, Core.Hints.HintService>();
        services.AddSingleton<IAchievementStore, AchievementStateStore>();
        services.AddSingleton<IFeatureAvailability>(FeatureAvailability.Shipped);
        services.AddSingleton<IAchievementService, AchievementService>();
        services.AddSingleton<IHighScoreService, HighScoreService>();
        services.AddSingleton<IStatisticsService, StatisticsService>();

        // The Daily: today's boards on the player's local clock, one attempt each, and the streak.
        services.AddSingleton<Core.Daily.IDailyService, Core.Daily.DailyService>();

        // The Arcade: its progress (also the title screen's world progress) and its economy on SQLite, the shared
        // sprite sheets, and the run the Arcade hub hands the game screen.
        services.AddSingleton<Core.Arcade.IArcadeProgressRepository, ArcadeProgressRepository>();
        services.AddSingleton<Core.Arcade.IArcadeRelicStore, ArcadeRelicStore>();
        services.AddSingleton<Core.Arcade.IPlayerJournalStore, PlayerJournalStore>();
        services.AddSingleton(sp => new Core.Arcade.ArcadeProgressService(
            Core.Arcade.ArcadeCatalog.Default,
            sp.GetRequiredService<Core.Arcade.IArcadeProgressRepository>(),
            sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<Core.Arcade.IArcadeProgressService>(sp => sp.GetRequiredService<Core.Arcade.ArcadeProgressService>());
        services.AddSingleton<Core.Arcade.IWorldProgress>(sp => sp.GetRequiredService<Core.Arcade.ArcadeProgressService>());
        services.AddSingleton<Core.Arcade.IArcadeEconomyRepository, ArcadeEconomyRepository>();
        services.AddSingleton<Core.Arcade.IArcadeEconomyService>(sp => new Core.Arcade.ArcadeEconomyService(
            Core.Arcade.ArcadeCatalog.Default.Economy,
            sp.GetRequiredService<Core.Arcade.IArcadeEconomyRepository>(),
            sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton(sp => Effects.ArcadeSprites.Load(sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(Effects.ArcadeSprites).FullName!)));
        services.AddSingleton<Core.Arcade.IIntroCardStore, ArcadeIntroCardRepository>();
        services.AddSingleton<Services.ArcadeLaunch>();

        services.AddSingleton<SoundFlowAudioDevice>();
        services.AddSingleton<ISoundEffectPlayer, SoundFlowSoundEffectPlayer>();
        services.AddSingleton<IMusicPlayer, SoundFlowMusicPlayer>();
        services.AddSingleton<IAudioManager, AudioManager>();

        // One effects service for the whole app: view models raise events on it, the broadcaster (its only sink)
        // fans them out to the effect layers on screen, and the effects settings feed it the player's preferences.
        services.AddSingleton<FxService>();
        services.AddSingleton<IFxService>(sp => sp.GetRequiredService<FxService>());
        services.AddSingleton<Effects.FxBroadcaster>();
        services.AddSingleton<Services.IPlatformMotion, Services.SystemPlatformMotion>();
        services.AddSingleton<Services.IEffectsSettings, Services.EffectsSettings>();
        services.AddSingleton<Services.IOnboarding, Services.Onboarding>();
        services.AddSingleton<Services.MusicDirector>();
        services.AddSingleton<Navigation.INavigationService, Navigation.NavigationService>();

        // The setup of the round being played: the Play hub and "New Round" select it, the game screen reads it.
        services.AddSingleton<Services.IGameSession, Services.GameSession>();
        services.AddSingleton<Services.IToastService, Services.ToastService>();
        services.AddSingleton<ViewModels.ErrorBannerViewModel>();
        services.AddSingleton<Services.IErrorBanner>(sp => sp.GetRequiredService<ViewModels.ErrorBannerViewModel>());
        services.AddSingleton<Services.IClipboardService>(sp => new Services.ConfirmingClipboardService(
            new Services.AvaloniaClipboardService(
                () => sp.GetRequiredService<MainWindow>(),
                sp.GetRequiredService<ILogger<Services.AvaloniaClipboardService>>()),
            sp.GetRequiredService<ISoundEffectPlayer>()));
        services.AddSingleton<Services.ILinkLauncher>(sp => new Services.AvaloniaLinkLauncher(
            () => sp.GetRequiredService<MainWindow>(),
            sp.GetRequiredService<ILogger<Services.AvaloniaLinkLauncher>>()));
        services.AddSingleton<Services.IThemeVariantTarget>(new Services.ApplicationThemeVariantTarget(application));
        services.AddSingleton<Services.IThemeService, Services.ThemeService>();
        services.AddSingleton<Services.IDisplaySettings, Services.DisplaySettings>();

        // Quit saves the window's state, then shuts the desktop lifetime down.
        services.AddSingleton<Services.IAppExit>(sp => new Services.AppExit(
            () => sp.GetRequiredService<MainWindow>().PrepareExitAsync(),
            () => (application.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(),
            sp.GetRequiredService<ILogger<Services.AppExit>>()));

        // The looks: the menu look for the menus, the chosen scape for each style's rounds, swapped as the player moves.
        services.AddSingleton<Looks.ILookAssetLoader, Looks.LookAssetLoader>();
        services.AddSingleton<Looks.ShippedLooks>();
        services.AddSingleton<Func<Looks.LookCatalog>>(sp => sp.GetRequiredService<Looks.ShippedLooks>().Read);
        services.AddSingleton<Looks.ILookResourceTarget>(new Looks.ApplicationLookResourceTarget(application));
        services.AddSingleton<Looks.LookService>();
        services.AddSingleton<Looks.ILookService>(sp => sp.GetRequiredService<Looks.LookService>());
        services.AddSingleton<Looks.LookDirector>();

        // The word trail follows the showing look's colors, in the theme the app shows.
        services.AddSingleton(sp => new Effects.LookTrailColors(
            sp.GetRequiredService<Looks.ILookService>(),
            sp.GetRequiredService<IFxService>(),
            () => application.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark ? Looks.LookVariant.Dark : Looks.LookVariant.Light));
        services.AddSingleton<Services.AppStartup>();
        services.AddSingleton<Credits.ICreditsSource, Credits.AssetCreditsSource>();
        services.AddSingleton<Credits.INoticesSource, Credits.ShippedNoticesSource>();

        // The title's props follow the Arcade's progress: each world's prop shows once the player reaches the world,
        // one world after another.
        services.AddSingleton<Services.ArcadeWorldProgress>();
        services.AddSingleton<Services.IWorldProgress>(sp => sp.GetRequiredService<Services.ArcadeWorldProgress>());
        services.AddSingleton<MainWindow>();

        services.AddTransient<ViewModels.MainMenuViewModel>();
        services.AddTransient<ViewModels.PlayViewModel>();
        services.AddTransient<ViewModels.MathGameViewModel>();
        services.AddTransient<ViewModels.MathRecordsViewModel>();
        services.AddTransient<ViewModels.CustomSetupViewModel>();
        services.AddTransient<ViewModels.GameViewModel>();
        services.AddTransient<ViewModels.RoundResultsViewModel>();
        services.AddTransient<ViewModels.HighScoresViewModel>();
        services.AddTransient<ViewModels.AchievementsViewModel>();
        services.AddTransient<ViewModels.StatisticsViewModel>();
        services.AddTransient<ViewModels.SettingsViewModel>();
        services.AddTransient<ViewModels.HowToPlayViewModel>();
        services.AddTransient<ViewModels.TutorialViewModel>();
        services.AddTransient<ViewModels.AboutViewModel>();
        services.AddTransient<ViewModels.ArcadeHubViewModel>();
        services.AddTransient<ViewModels.TileopediaViewModel>();
        services.AddTransient<ViewModels.BoardStylesViewModel>();
        services.AddTransient<ViewModels.OnlineLobbyViewModel>();
        services.AddTransient<ViewModels.PlayerJournalViewModel>();
        services.AddTransient<ViewModels.LoadoutViewModel>();
        services.AddTransient<ViewModels.ArcadeGameViewModel>();
    }

    /// <summary>Initializes the dictionary used by every local play mode.</summary>
    /// <param name="services">The game services.</param>
    internal static void InitializeDictionary(IServiceProvider services)
    {
        TrieDictionaryProvider trie = (TrieDictionaryProvider)services.GetRequiredService<IDictionaryProvider>();
        using Stream wordStream = typeof(App).Assembly.GetManifestResourceStream("Baffleword.App.Assets.WordLists.english.txt")!;
        WordListLoader loader = services.GetRequiredService<WordListLoader>();
        trie.LoadWords(loader.LoadFromStream(wordStream));
    }

    private static void ConfigureLogging()
    {
        string logDirectory = AppPaths.GetLogDirectory();
        Directory.CreateDirectory(logDirectory);

#pragma warning disable CA1305 // Serilog builder API does not accept IFormatProvider.
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Debug()
            .WriteTo.File(
                Path.Combine(logDirectory, "baffleword-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 10,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();
#pragma warning restore CA1305
    }

    private static async Task LoadAudioSettingsAsync(IServiceProvider services)
    {
        IAudioManager audioManager = services.GetRequiredService<IAudioManager>();
        ISettingsRepository settingsRepo = services.GetRequiredService<ISettingsRepository>();

        string? sfxSetting = await settingsRepo.GetAsync("SfxVolume").ConfigureAwait(true);
        if (sfxSetting != null && double.TryParse(sfxSetting, CultureInfo.InvariantCulture, out double sfxVol))
        {
            audioManager.SoundEffects.Volume = (float)sfxVol;
        }

        string? musicSetting = await settingsRepo.GetAsync("MusicVolume").ConfigureAwait(true);
        if (musicSetting != null && double.TryParse(musicSetting, CultureInfo.InvariantCulture, out double musicVol))
        {
            audioManager.Music.Volume = (float)musicVol;
        }

        string? sfxMuted = await settingsRepo.GetAsync("SfxMuted").ConfigureAwait(true);
        if (sfxMuted != null && bool.TryParse(sfxMuted, out bool sfxMute) && sfxMute)
        {
            audioManager.SoundEffects.IsMuted = true;
        }

        string? musicMuted = await settingsRepo.GetAsync("MusicMuted").ConfigureAwait(true);
        if (musicMuted != null && bool.TryParse(musicMuted, out bool musicMute) && musicMute)
        {
            audioManager.Music.IsMuted = true;
        }

        // The sounds and music are packed inside the game's assembly, never shipped as loose files. They decode on worker
        // threads, so the splash stays responsive.
        await Task.Run(() => audioManager.Initialize(AudioBank.FromAssembly(typeof(App).Assembly))).ConfigureAwait(true);
    }

    // The splash: the menu look's logo in the theme the window opens in, decoded off the UI thread before the window
    // shows, so its first frame has it. It is decoration, so a missing or unreadable picture leaves the plain gradient.
    private static async Task PrepareSplashAsync(MainWindow window, bool dark)
    {
        string path = Path.Combine(
            AppContext.BaseDirectory, "Assets", "Looks", Looks.LookCatalog.MenuLookId, "title", dark ? "logo-dark.png" : "logo-light.png");
        try
        {
            Avalonia.Media.Imaging.Bitmap logo = await Task.Run(() =>
            {
                using FileStream stream = File.OpenRead(path);
                return Avalonia.Media.Imaging.Bitmap.DecodeToWidth(stream, SplashLogoWidth);
            }).ConfigureAwait(true);
            window.ShowSplash(logo);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Warning(ex, "No splash logo at {Path}", path);
        }
    }

    // Hands the window to the lifetime and shows it where and how the player left it.
    private static void ShowMainWindow(IClassicDesktopStyleApplicationLifetime desktop, MainWindow window)
    {
        if (window.IsVisible)
        {
            return;
        }

        window.PrepareToShow();
        desktop.MainWindow = window;
        window.Show();
    }

    private async Task ShowSplashAsync(IClassicDesktopStyleApplicationLifetime desktop, MainWindow window)
    {
        await PrepareSplashAsync(window, ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark).ConfigureAwait(true);
        ShowMainWindow(desktop, window);
        await window.WaitForFirstFrameAsync().ConfigureAwait(true);
    }

    private async Task InitializeAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (_serviceProvider is null)
        {
            return;
        }

        try
        {
            IServiceProvider services = _serviceProvider;

            // The two slow reads that need nothing else start first, on worker threads: the 200,000-word trie and the looks.
            Task dictionary = Task.Run(() => InitializeDictionary(services));
            Looks.ShippedLooks looks = services.GetRequiredService<Looks.ShippedLooks>();
            Services.AppStartup startup = services.GetRequiredService<Services.AppStartup>();
            MainWindow window = services.GetRequiredService<MainWindow>();
            async Task ShowAsync()
            {
                await ShowSplashAsync(desktop, window).ConfigureAwait(true);
                await looks.WaitAsync().ConfigureAwait(true);
            }

            await startup.RunAsync(ShowAsync, async () =>
            {
                await LoadAudioSettingsAsync(services).ConfigureAwait(true);
                await dictionary.ConfigureAwait(true);

                // The worlds reached, before the title shows them (a failure leaves only Verdant Meadow reached).
                await services.GetRequiredService<Services.ArcadeWorldProgress>().TryRefreshAsync().ConfigureAwait(true);

                // The directors pick each screen's music and look from here on, starting with the main menu.
                services.GetRequiredService<Services.MusicDirector>().Start();
                services.GetRequiredService<Looks.LookDirector>().Start();

                // The word trail takes each look's colors, and a theme change re-reads them.
                Effects.LookTrailColors trail = services.GetRequiredService<Effects.LookTrailColors>();
                trail.Start();
                ActualThemeVariantChanged += (_, _) => trail.Refresh();
            }).ConfigureAwait(true);

            Log.Information("Baffleword application started");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Fatal(ex, "Application initialization failed");
            ShowStartupError(desktop, ex);
        }
    }

    /// <summary>
    /// Replaces the main window's content with the start-up error screen, so the player learns what happened
    /// (for example, saved data from a newer Baffleword) instead of the game silently closing. If even that fails,
    /// the application exits with a failure code.
    /// </summary>
    /// <param name="desktop">The desktop lifetime.</param>
    /// <param name="exception">The exception that stopped start-up.</param>
    private void ShowStartupError(IClassicDesktopStyleApplicationLifetime desktop, Exception exception)
    {
        try
        {
            if (_serviceProvider is null)
            {
                desktop.Shutdown(1);
                return;
            }

            // A failure before the window showed (the database, say) still shows it, with the error screen.
            MainWindow window = _serviceProvider.GetRequiredService<MainWindow>();
            ShowMainWindow(desktop, window);

            Startup.StartupError error = Startup.StartupError.FromException(exception, AppPaths.GetLogDirectory(), AppPaths.GetDatabasePath());
            Log.Information("Showing the start-up error screen ({Kind})", error.Kind);

            // The window's own content (navigation frame, toasts) is never used again in this run, so the error
            // screen takes the whole window. App.axaml maps the view model to its view.
            window.Content = new ViewModels.StartupErrorViewModel(
                error,
                new Startup.WindowStartupErrorActions(window, desktop),
                _serviceProvider.GetRequiredService<ILogger<ViewModels.StartupErrorViewModel>>());
        }
        catch (Exception displayError) when (displayError is not OutOfMemoryException)
        {
            Log.Fatal(displayError, "Could not show the start-up error screen");
            desktop.Shutdown(1);
        }
    }

    private void OnDesktopExit()
    {
        Log.Information("Baffleword application shutting down");
        _serviceProvider?.Dispose();
        Log.CloseAndFlush();
    }
}
