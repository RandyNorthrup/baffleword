// <copyright file="Screens.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Baffleword.App.Controls;
using Baffleword.App.Credits;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Startup;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Audio;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Data.Migrations;
using Baffleword.Fx;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

/// <summary>
/// Every screen of the app, built from its real view and view model with realistic data behind
/// faked services.
/// </summary>
internal static class Screens
{
    /// <summary>
    /// The square a board passed to <see cref="NewGame"/> marks as blocked.
    /// </summary>
    public const string BlockedSquare = "#";

    /// <summary>
    /// Gets the longest a screen is given to finish animating in before it is judged: more than its longest entrance
    /// animation (half a second).
    /// </summary>
    public static TimeSpan SettleTime { get; } = TimeSpan.FromMilliseconds(650);

    /// <summary>
    /// Gets every screen, in navigation order.
    /// </summary>
    public static IReadOnlyList<ScreenSpec> All { get; } =
    [
        new("01-main-menu", _ => View(new MainMenuView(), MainMenu())),
        new("01b-main-menu-minimum-size", _ => View(new MainMenuView(), MainMenu()), Width: 800, Height: 600),
        new("01c-play-hub", _ => View(new PlayView(), Play(lastPlayed: GameSetup.Tournament(GameMode.BigBoard)))),
        new("01d-play-hub-minimum-size", _ => View(new PlayView(), Play(lastPlayed: GameSetup.Tournament(GameMode.BigBoard))), Width: 800, Height: 600),
        new("02-game", _ => View(new GameView(), Game(paused: false))),
        new("02b-game-casual", _ => View(new GameView(), CasualGame(hint: true)), Width: 800, Height: 600),
        new("02d-daily-ready", _ => View(new GameView(), DailyReady())),
        new("02c-game-casual-finish", _ => View(new GameView(), CasualGame(hint: false, confirmFinish: true)), AfterShow: Settle),
        new("03-game-paused", _ => View(new GameView(), Game(paused: true)), AfterShow: Settle),
        new("04-round-results", _ => View(new RoundResultsView(), Results()), AfterShow: Settle),
        new("04b-round-results-casual", _ => View(new RoundResultsView(), CasualResults()), AfterShow: Settle),
        new("04c-round-results-custom", _ => View(new RoundResultsView(), CustomResults()), AfterShow: Settle),
        new("05-round-results-missed-expanded", _ => View(new RoundResultsView(), Results()), AfterShow: window => Settle(window, ExpandMissedWords)),
        new("06-high-scores", _ => View(new HighScoresView(), HighScores())),
        new("07-achievements", _ => View(new AchievementsView(), Achievements())),
        new("08-statistics", _ => View(new StatisticsView(), Statistics())),
        new("08b-statistics-load-failed", _ => View(new StatisticsView(), StatisticsThatFailed())),
        new("09-settings", theme => View(new SettingsView(), Settings(theme == ThemeVariant.Dark ? ThemePreference.Dark : ThemePreference.Light))),
        new("10-how-to-play", _ => View(new HowToPlayView(), HowToPlayAt("Basics"))),
        new("10b-how-to-play-arcade", _ => View(new HowToPlayView(), HowToPlayAt("Arcade"))),
        new("10d-how-to-play-math", _ => View(new HowToPlayView(), HowToPlayAt("Math"))),
        new("10c-how-to-play-minimum-size", _ => View(new HowToPlayView(), HowToPlayAt("Basics")), Width: 800, Height: 600),
        new("11-about", _ => View(new AboutView(), About())),
        new("11b-about-credits", _ => View(new AboutView(), About()), AfterShow: ScrollToMiddle),
        new("11c-about-licenses", _ => View(new AboutView(), About(showLicenses: true))),
        new("14-custom-setup", _ => View(new CustomSetupView(), CustomSetup(GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(10), 5, hintsEnabled: false)))),
        new("14b-custom-setup-minimum-size", _ => View(new CustomSetupView(), CustomSetup(null)), Width: 800, Height: 600),
        new("15-play-hub-daily-played", _ => View(new PlayView(), Play(daily: PlayedDaily())), Width: 800, Height: 600),
        new("15b-play-hub-board-code", _ => View(new PlayView(), Play()), Width: 800, Height: 600, AfterShow: ScrollToBoardCode),
        new("16-round-results-daily", _ => View(new RoundResultsView(), DailyResults()), AfterShow: Settle),
        new("16b-round-results-daily-minimum-size", _ => View(new RoundResultsView(), DailyResults()), Width: 800, Height: 600, AfterShow: Settle),
        new("13-startup-error-newer-database", _ => View(new StartupErrorView(), StartupError(NewerDatabase()))),
        new("13b-startup-error-migration-minimum-size", _ => View(new StartupErrorView(), StartupError(FailedMigration())), Width: 800, Height: 600),
        new("17-arcade-hub", _ => ArcadeScreenBuilds.Hub()),
        new("17d-tileopedia", _ => ArcadeScreenBuilds.Tileopedia(), AfterShow: ShowPreview),
        new("23-board-styles", _ => FirstReleaseScreens.Styles(false)),
        new("23b-word-trails", _ => FirstReleaseScreens.Styles(true)),
        new("24-player-progress", _ => FirstReleaseScreens.Journal()),
        new("25-loadout", _ => FirstReleaseScreens.Loadout()),
        new("26-online-play", _ => FirstReleaseScreens.Online()),
        new("18l-weekly-gauntlet", _ => ArcadeScreenBuilds.Weekly()),
        new("17b-arcade-primer", _ => ArcadeScreenBuilds.Primer(), AfterShow: Settle),
        new("17c-arcade-primer-minimum-size", _ => ArcadeScreenBuilds.Primer(), Width: 800, Height: 600, AfterShow: Settle),
        new("18-arcade-game", _ => ArcadeScreenBuilds.Game()),
        new("18b-arcade-game-endless", _ => ArcadeScreenBuilds.Endless()),
        new("18c-arcade-level-complete", _ => ArcadeScreenBuilds.LevelComplete(), AfterShow: Settle),
        new("18d-arcade-shop", _ => ArcadeScreenBuilds.Shop(), AfterShow: Settle),
        new("18e-arcade-paused", _ => ArcadeScreenBuilds.Paused(), AfterShow: Settle),
        new("18f-arcade-game-minimum-size", _ => ArcadeScreenBuilds.Game(), Width: 800, Height: 600),
        new("18g-arcade-level-failed", _ => ArcadeScreenBuilds.LevelFailed(), AfterShow: Settle),
        new("18h-arcade-endless-over", _ => ArcadeScreenBuilds.EndlessOver(), AfterShow: Settle),
        new("18i-arcade-world-cleared", _ => ArcadeScreenBuilds.WorldCleared(), AfterShow: Settle),
        new("18j-arcade-endless-best", _ => ArcadeScreenBuilds.EndlessBest(), AfterShow: Settle),
        new("18k-arcade-intro-card", _ => ArcadeScreenBuilds.IntroCard(), AfterShow: Settle),
        new("04d-round-results-trophy", _ => Held(View(new RoundResultsView(), Results(firstInTable: true))), AfterShow: Settle),
        new("16c-round-results-daily-streak", _ => Held(View(new RoundResultsView(), DailyStreakResults())), AfterShow: Settle),
        new("19-scape-picker-casual", _ => View(new PlayView(), Play()), AfterShow: window => Settle(window, w => OpenScapePicker(w, Looks.ScapeFamily.Casual))),
        new("19b-scape-picker-tournament", _ => View(new PlayView(), Play()), AfterShow: window => Settle(window, w => OpenScapePicker(w, Looks.ScapeFamily.Tournament))),
        new("19c-scape-picker-daily", _ => View(new PlayView(), Play()), AfterShow: window => Settle(window, w => OpenScapePicker(w, Looks.ScapeFamily.Daily))),
        new("22-tracing-board", _ => View(new TutorialView(), Tutorial(TutorialStep.Trace))),
        new("22b-tracing-board-rotate", _ => View(new TutorialView(), Tutorial(TutorialStep.Rotate))),
        new("22c-tracing-board-minimum-size", _ => View(new TutorialView(), Tutorial(TutorialStep.Done)), Width: 800, Height: 600),
        new("21-error-banner", _ => WithErrorBanner(View(new PlayView(), Play()), ErrorMessages.RoundStartFailed)),
        new("21b-error-banner-minimum-size", _ => WithErrorBanner(View(new PlayView(), Play()), ErrorMessages.DailyAlreadyPlayed(GameMode.SuperBoard)), Width: 800, Height: 600),
        new("13c-startup-error-unexpected", _ => View(new StartupErrorView(), StartupError(new InvalidOperationException("The word list is empty.")))),
    ];

    /// <summary>
    /// Gets the Play hub's scape picker screens: one per family, open over the hub.
    /// </summary>
    public static IReadOnlyList<string> ScapePickerScreens { get; } = ["19-scape-picker-casual", "19b-scape-picker-tournament", "19c-scape-picker-daily"];

    /// <summary>
    /// Gets the words of the STAR/ENIL/TOPS/DQuER board that a Casual or hinted round knows from the start: seven of
    /// three letters, seven of four, three of five and one of six.
    /// </summary>
    public static IReadOnlyList<string> BoardWords { get; } =
    [
        "ANT", "NET", "POT", "TAN", "TEN", "TON", "TOP",
        "NOTE", "RAIL", "SNIT", "SPOT", "STAR", "TONE", "TOPS",
        "QUOTE", "RAILS", "STAIN",
        "QUOTES",
    ];

    /// <summary>
    /// Gets the log folder the start-up error screens show: a fixed example, so captures do not depend on the machine.
    /// </summary>
    public static string ExampleLogDirectory => @"C:\Users\Player\AppData\Local\Baffleword\Logs";

    /// <summary>
    /// Gets the date every captured Daily screen shows: 2026-10-20, a Tuesday.
    /// </summary>
    public static DateOnly DailyDate { get; } = new(2026, 10, 20);

    /// <summary>
    /// Gets the seed of the boards captured screens play, so their results show a board code: the documented example,
    /// <c>0K3M9X2QHT7B1</c>.
    /// </summary>
    public static Core.Random.BoardSeed ExampleSeed { get; } = Core.Random.BoardSeed.Parse("0K3M9X2QHT7B1");

    /// <summary>
    /// Creates a Daily where today's Standard Daily was played to the end (47 points, 18 of 52 words, longest six
    /// letters), the Big Board Daily was quit after 9 points, and the Super Board Daily is still unplayed, on a 5-day
    /// streak with a best of 12.
    /// </summary>
    /// <returns>The Daily service.</returns>
    public static IDailyService PlayedDaily() => Daily(
        [
            DailyAttempt(GameMode.Standard, DailyOutcome.Completed, 47, 18, 52, "STRAIN"),
            DailyAttempt(GameMode.BigBoard, DailyOutcome.Quit, 9, 6, 61, "TRAINS"),
        ],
        new DailyStreak(5, 12, DailyDate));

    /// <summary>
    /// Creates the How to Play guide open at a section.
    /// </summary>
    /// <param name="section">The section's title.</param>
    /// <returns>The view model.</returns>
    public static HowToPlayViewModel HowToPlayAt(string section)
    {
        var guide = new HowToPlayViewModel(Navigation(), new Mock<IOnboarding>().Object);
        guide.Sections.Single(s => s.Title == section).SelectCommand.Execute(null);
        return guide;
    }

    /// <summary>
    /// Creates the tracing tutorial at a step, leading into a round, as on the first Play.
    /// </summary>
    /// <param name="step">The step to show.</param>
    /// <returns>The view model.</returns>
    public static TutorialViewModel Tutorial(TutorialStep step)
    {
        var onboarding = new Onboarding(new Mock<ISettingsRepository>().Object, NullLogger<Onboarding>.Instance);
        onboarding.Request(GameSetup.Tournament(GameMode.Standard), TutorialReturn.PlayRound);
        var tutorial = new TutorialViewModel(Navigation(), new Mock<IGameSession>().Object, onboarding, NullLogger<TutorialViewModel>.Instance);
        if (step >= TutorialStep.Rotate)
        {
            tutorial.BeginTrace(tutorial.Tiles[0]);
            tutorial.ExtendTrace(tutorial.Tiles[1]);
            tutorial.ExtendTrace(tutorial.Tiles[2]);
            tutorial.EndTrace();
        }

        if (step >= TutorialStep.Pause)
        {
            tutorial.RotateCommand.Execute(null);
        }

        if (step >= TutorialStep.Done)
        {
            tutorial.PauseCommand.Execute(null);
        }

        return tutorial;
    }

    /// <summary>
    /// Puts the error banner, showing a message, over a screen, as the window does.
    /// </summary>
    /// <param name="screen">The screen under the banner.</param>
    /// <param name="message">The banner's message.</param>
    /// <returns>The screen with the banner over it.</returns>
    public static Control WithErrorBanner(Control screen, string message)
    {
        var banner = new ErrorBannerViewModel();
        banner.Show(message);
        return new Grid { Children = { screen, new ErrorBannerView { DataContext = banner } } };
    }

    /// <summary>
    /// Creates the results of today's Standard Daily, played to the end: 7 of the board's 18 words, a 5-day streak.
    /// </summary>
    /// <returns>The view model.</returns>
    public static RoundResultsViewModel DailyResults()
    {
        GameRound round = ScreenRound(GameSetup.Daily(GameMode.Standard, DailyDate), "QUOTES", "STAIN", "RAIL", "STAR", "TOPS", "ANT", "TON");
        DailyResult result = DailyResult.From(round, DailyOutcome.Completed, new DateTime(2026, 10, 20, 18, 3, 0, DateTimeKind.Utc));
        var viewModel = new RoundResultsViewModel(Navigation(), new Mock<IGameSession>().Object, new Mock<IClipboardService>().Object, NullLogger<RoundResultsViewModel>.Instance);
        viewModel.LoadResults(round, isNewHighScore: false, new DailyCompletion(result, new DailyStreak(5, 12, DailyDate), Recorded: true));
        return viewModel;
    }

    /// <summary>
    /// Opens one family's scape picker over the Play hub, as its Scape button does, and lets its cards lay out.
    /// </summary>
    /// <param name="window">The window showing the hub.</param>
    /// <param name="family">The family whose picker opens.</param>
    public static void OpenScapePicker(Window window, Looks.ScapeFamily family)
    {
        var hub = (PlayViewModel)RenderHost.Find<PlayView>(window).DataContext!;
        ScapePickerViewModel picker = family switch
        {
            Looks.ScapeFamily.Casual => hub.CasualScape,
            Looks.ScapeFamily.Daily => hub.DailyScape,
            _ => hub.TournamentScape,
        };
        picker.OpenCommand.Execute(null);
        RenderHost.Pump(6);
    }

    /// <summary>
    /// Scrolls the Play hub so its board code section is in view.
    /// </summary>
    /// <param name="window">The window showing the hub.</param>
    public static void ScrollToBoardCode(Window window)
    {
        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window, s => s.Name == "HubScroller");
        StackPanel section = RenderHost.Find<StackPanel>(window, p => p.Name == "BoardCodeSection");
        Point top = section.TranslatePoint(default, (Visual)scroller.Content!) ?? default;
        scroller.Offset = new Vector(0, Math.Clamp(top.Y - 8, 0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height)));
        RenderHost.Pump(6);
    }

    /// <summary>
    /// Creates a navigation service that ignores navigation requests.
    /// </summary>
    /// <returns>The navigation service.</returns>
    public static INavigationService Navigation() => new Mock<INavigationService>().Object;

    /// <summary>
    /// Creates a Daily service fixed on <see cref="DailyDate"/>, 4:12:09 before the next Dailies, with the given
    /// attempts spent and streak; nothing played by default. Starting a Daily always succeeds.
    /// </summary>
    /// <param name="results">The attempts already spent that day.</param>
    /// <param name="streak">The streak.</param>
    /// <returns>The Daily service.</returns>
    public static IDailyService Daily(IReadOnlyList<DailyResult>? results = null, DailyStreak streak = default)
    {
        var daily = new Mock<IDailyService>();
        daily.SetupGet(d => d.Boards).Returns([GameMode.Standard, GameMode.BigBoard, GameMode.SuperBoard]);
        daily.SetupGet(d => d.Today).Returns(DailyDate);
        daily.SetupGet(d => d.TimeUntilNextDaily).Returns(new TimeSpan(4, 12, 9));
        daily.Setup(d => d.GetDayAsync(It.IsAny<DateOnly>())).ReturnsAsync((DateOnly day) => new DailyDay(day, results ?? [], streak));
        daily.Setup(d => d.GetTopAsync(It.IsAny<GameMode>(), It.IsAny<int>())).ReturnsAsync([]);
        daily.Setup(d => d.TryBeginAsync(It.IsAny<GameSetup>())).ReturnsAsync(true);
        daily.Setup(d => d.FlushAsync()).Returns(Task.CompletedTask);
        return daily.Object;
    }

    /// <summary>
    /// Creates the main menu view model, with every world reached unless a progress is given.
    /// </summary>
    /// <param name="progress">The worlds the player has reached; every world by default, as in the game until M6.</param>
    /// <returns>The view model.</returns>
    public static MainMenuViewModel MainMenu(IWorldProgress? progress = null) => new(Navigation(), progress ?? new AllWorldsReached(), AppExit());

    /// <summary>
    /// Creates a Quit that does nothing, for the title's screens.
    /// </summary>
    /// <returns>The exit.</returns>
    public static IAppExit AppExit() => new Mock<IAppExit>().Object;

    /// <summary>
    /// Creates the Play hub view model, with <paramref name="lastPlayed"/> as the player's last setup.
    /// </summary>
    /// <param name="lastPlayed">The last setup the player chose, or <see langword="null"/> for none.</param>
    /// <param name="session">The session the cards select their setups in; a fake by default.</param>
    /// <param name="navigation">The navigation service; one that ignores requests by default.</param>
    /// <param name="daily">The Daily; by default nothing is played yet on <see cref="DailyDate"/>.</param>
    /// <returns>The view model, with the last-played card already marked.</returns>
    public static PlayViewModel Play(GameSetup? lastPlayed = null, IGameSession? session = null, INavigationService? navigation = null, IDailyService? daily = null)
    {
        if (session is null)
        {
            var fake = new Mock<IGameSession>();
            fake.Setup(s => s.LoadLastSetupAsync()).ReturnsAsync(lastPlayed);
            fake.Setup(s => s.SelectAsync(It.IsAny<GameSetup>())).Returns(Task.CompletedTask);
            session = fake.Object;
        }

        var viewModel = new PlayViewModel(navigation ?? Navigation(), session, daily ?? Daily(), new Mock<IClipboardService>().Object, HeadlessTestApp.Looks, NullLogger<PlayViewModel>.Instance);
        RenderHost.PumpUntil(() => viewModel.LoadTask.IsCompleted, "the Play hub");
        return viewModel;
    }

    /// <summary>
    /// Creates the start-up error screen for a failure.
    /// </summary>
    /// <param name="failure">The exception that stopped start-up.</param>
    /// <returns>The view model.</returns>
    public static StartupErrorViewModel StartupError(Exception failure) =>
        new(
            Startup.StartupError.FromException(failure, ExampleLogDirectory, @"C:\Users\Player\AppData\Local\Baffleword\baffleword.db"),
            new Mock<IStartupErrorActions>().Object,
            NullLogger<StartupErrorViewModel>.Instance);

    /// <summary>
    /// Gets the error a newer Baffleword's database raises.
    /// </summary>
    /// <returns>The exception.</returns>
    public static Exception NewerDatabase() => new UnsupportedDatabaseVersionException(databaseVersion: 3, supportedVersion: 2);

    /// <summary>
    /// Gets the error a failed, rolled-back migration raises.
    /// </summary>
    /// <returns>The exception.</returns>
    public static Exception FailedMigration() =>
        new DatabaseMigrationException("Database migration 2 (setup groundwork) failed and was rolled back. The database stays at schema version 1.");

    /// <summary>
    /// Creates a round-results view model for a Big Board round with a new high score and 20 missed words; with
    /// <paramref name="firstInTable"/>, the score leads its table and the results open the trophy stage.
    /// </summary>
    /// <param name="firstInTable">Whether the score is first in its high-score table.</param>
    /// <returns>The view model.</returns>
    public static RoundResultsViewModel Results(bool firstInTable = false)
    {
        BoardCell[][] cells = Enumerable.Range(0, 5)
            .Select(r => Enumerable.Range(0, 5).Select(c => new BoardCell(((char)('A' + ((r * 5) + c))).ToString(), r, c)).ToArray())
            .ToArray();
        var round = new GameRound(new GameBoard(cells), TimeSpan.FromMinutes(3), 4, GameMode.BigBoard) { BoardSeed = ExampleSeed };
        (string Word, WordStatus Status, int Points)[] submitted =
        [
            ("RAIN", WordStatus.Valid, 1),
            ("STERN", WordStatus.Valid, 2),
            ("TRAINS", WordStatus.Valid, 3),
            ("LENT", WordStatus.Valid, 1),
            ("STRAINER", WordStatus.Valid, 11),
            ("SNARE", WordStatus.Valid, 2),
            ("RETAINS", WordStatus.Valid, 5),
            ("ZEBRA", WordStatus.NotOnBoard, 0),
        ];
        foreach ((string word, WordStatus status, int points) in submitted)
        {
            round.AddWordResult(new WordResult(word, status, points));
        }

        string[] missed =
        [
            "TIRE", "STAIN", "INSERT", "ENTRAILS", "RITE", "LATRINE", "SATIN", "TIER", "ALERTS", "TRAINEES",
            "SNIT", "RESIN", "RATLINE", "INTERS", "LINT", "RINSE", "SALTIER", "NEST", "SINTER", "TRIES",
        ];
        List<string> all = [.. missed, "RAIN", "STERN", "TRAINS", "LENT", "STRAINER", "SNARE", "RETAINS"];
        round.AllPossibleWords = all;
        round.TotalPossibleWords = all.Count;

        var viewModel = new RoundResultsViewModel(Navigation(), new Mock<IGameSession>().Object, new Mock<IClipboardService>().Object, NullLogger<RoundResultsViewModel>.Instance);
        viewModel.LoadResults(round, isNewHighScore: true, daily: null, firstInTable);
        return viewModel;
    }

    /// <summary>
    /// Creates the results of today's Standard Daily, played to the end on the day the streak reached seven: the trophy
    /// stage, headed "7-Day Streak!".
    /// </summary>
    /// <returns>The view model.</returns>
    public static RoundResultsViewModel DailyStreakResults()
    {
        GameRound round = ScreenRound(GameSetup.Daily(GameMode.Standard, DailyDate), "QUOTES", "STAIN", "RAIL", "STAR", "TOPS", "ANT", "TON");
        DailyResult result = DailyResult.From(round, DailyOutcome.Completed, new DateTime(2026, 10, 20, 18, 3, 0, DateTimeKind.Utc));
        var viewModel = new RoundResultsViewModel(Navigation(), new Mock<IGameSession>().Object, new Mock<IClipboardService>().Object, NullLogger<RoundResultsViewModel>.Instance);
        viewModel.LoadResults(round, isNewHighScore: false, new DailyCompletion(result, new DailyStreak(7, 12, DailyDate), Recorded: true) { StreakGrew = true });
        return viewModel;
    }

    /// <summary>
    /// Creates the results of a Casual Standard round: 7 of 18 words found with two hints. It is passed as a new high
    /// score to show that an unranked round never gets the banner.
    /// </summary>
    /// <returns>The view model.</returns>
    public static RoundResultsViewModel CasualResults()
    {
        GameRound round = ScreenRound(GameSetup.Casual(GameMode.Standard), "QUOTES", "STAIN", "RAIL", "STAR", "TOPS", "ANT", "TON");
        round.RecordHint();
        round.RecordHint();
        var viewModel = new RoundResultsViewModel(Navigation(), new Mock<IGameSession>().Object, new Mock<IClipboardService>().Object, NullLogger<RoundResultsViewModel>.Instance);
        viewModel.LoadResults(round, isNewHighScore: true);
        return viewModel;
    }

    /// <summary>
    /// Creates the results of a Custom 6 x 6 round with a 10-minute timer and minimum length 5.
    /// </summary>
    /// <returns>The view model.</returns>
    public static RoundResultsViewModel CustomResults()
    {
        GameRound round = ScreenRound(GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(10), 5, hintsEnabled: true), "QUOTES", "STAIN", "RAILS");
        round.RecordHint();
        var viewModel = new RoundResultsViewModel(Navigation(), new Mock<IGameSession>().Object, new Mock<IClipboardService>().Object, NullLogger<RoundResultsViewModel>.Instance);
        viewModel.LoadResults(round);
        return viewModel;
    }

    /// <summary>
    /// Creates the Custom setup screen, starting from <paramref name="last"/> (or the defaults).
    /// </summary>
    /// <param name="last">The last Custom rules, or <see langword="null"/> for none.</param>
    /// <returns>The view model, with its last rules loaded.</returns>
    public static CustomSetupViewModel CustomSetup(GameSetup? last)
    {
        var session = new Mock<IGameSession>();
        session.Setup(s => s.LoadLastSetupAsync(PlayStyle.Custom)).ReturnsAsync(last);
        var viewModel = new CustomSetupViewModel(Navigation(), session.Object, NullLogger<CustomSetupViewModel>.Instance);
        RenderHost.PumpUntil(() => viewModel.LoadTask.IsCompleted, "the Custom setup");
        return viewModel;
    }

    /// <summary>
    /// Creates a Casual round in progress on the STAR/ENIL/TOPS/DQuER board: five words found (completing the
    /// six-letter length), optionally a hint showing and optionally the finish confirmation open.
    /// </summary>
    /// <param name="hint">Whether to ask for a hint (twice, so its length and opening show).</param>
    /// <param name="confirmFinish">Whether to open the finish confirmation.</param>
    /// <param name="effects">The effects service; none by default.</param>
    /// <returns>The view model; dispose it to stop its timer.</returns>
    public static GameViewModel CasualGame(bool hint, bool confirmFinish = false, IFxService? effects = null)
    {
        GameViewModel viewModel = NewGame(effects ?? NullFxService.Instance, out _, GameSetup.Casual(GameMode.Standard));
        int[][][] paths =
        [
            [[3, 1], [2, 1], [2, 0], [1, 0], [0, 0]],
            [[0, 0], [0, 1], [0, 2], [0, 3]],
            [[2, 0], [2, 1], [2, 2], [2, 3]],
            [[0, 2], [1, 1], [0, 1]],
            [[2, 0], [2, 1], [1, 1]],
        ];
        foreach (int[][] path in paths)
        {
            Trace(viewModel, path);
            viewModel.EndDragSelection();
        }

        if (hint)
        {
            viewModel.HintCommand.Execute(null);
            viewModel.HintCommand.Execute(null);
        }

        if (confirmFinish)
        {
            viewModel.FinishCommand.Execute(null);
        }

        return viewModel;
    }

    /// <summary>
    /// Creates the achievements view model with the real catalog, every third achievement unlocked.
    /// </summary>
    /// <returns>The view model.</returns>
    public static AchievementsViewModel Achievements() =>
        new(AchievementCatalog(unlockedIds: [1, 2, 4, 6, 8, 11, 14, 15, 19, 21, 23, 25]), Navigation());

    /// <summary>
    /// Creates an achievement service with the real catalog and the given achievements unlocked.
    /// </summary>
    /// <param name="unlockedIds">The unlocked achievement Ids.</param>
    /// <returns>The achievement service.</returns>
    public static IAchievementService AchievementCatalog(IReadOnlyCollection<int> unlockedIds)
    {
        var service = new AchievementService(NullLogger<AchievementService>.Instance);
        service.LoadState(unlockedIds
            .Select(id => new Achievement { Id = id, IsUnlocked = true, UnlockedAt = new DateTime(2026, 10, 19, 18, 30, 0, DateTimeKind.Utc) })
            .ToList());
        return service;
    }

    /// <summary>
    /// Creates the About view model from the shipped credits files and the shipped notices.
    /// </summary>
    /// <param name="showLicenses">Whether to open the third-party licenses.</param>
    /// <returns>The view model.</returns>
    public static AboutViewModel About(bool showLicenses = false)
    {
        var viewModel = new AboutViewModel(Navigation(), new AssetCreditsSource(), new ShippedNoticesSource(NullLogger<ShippedNoticesSource>.Instance), new Mock<ILinkLauncher>().Object, NullLogger<AboutViewModel>.Instance);
        if (showLicenses)
        {
            viewModel.ToggleLicensesCommand.Execute(null);
        }

        return viewModel;
    }

    /// <summary>
    /// Creates the settings view model with the given theme selected.
    /// </summary>
    /// <param name="preference">The selected theme.</param>
    /// <returns>The view model.</returns>
    public static SettingsViewModel Settings(ThemePreference preference)
    {
        var audio = new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock };
        Mock.Get(audio.Object.SoundEffects).SetupGet(p => p.Volume).Returns(0.8f);
        Mock.Get(audio.Object.Music).SetupGet(p => p.Volume).Returns(0.45f);
        var theme = new Mock<IThemeService>();
        theme.SetupGet(t => t.CurrentPreference).Returns(preference);
        return new SettingsViewModel(
            new Mock<ISettingsRepository>().Object,
            Navigation(),
            audio.Object,
            theme.Object,
            new Mock<IEffectsSettings>().Object,
            new Mock<IDisplaySettings>().Object,
            NullLogger<SettingsViewModel>.Instance,
            new Mock<Core.Arcade.IIntroCardStore>().Object,
            new Mock<IOnboarding>().Object);
    }

    /// <summary>
    /// Creates a Standard game in progress with eight words found and a word being traced.
    /// </summary>
    /// <param name="paused">Whether to pause the round.</param>
    /// <param name="effects">The effects service the round raises its events on; none by default.</param>
    /// <returns>The view model; dispose it to stop its timer.</returns>
    public static GameViewModel Game(bool paused, IFxService? effects = null)
    {
        GameViewModel viewModel = NewGame(effects ?? NullFxService.Instance, out _);

        int[][][] paths =
        [
            [[0, 0], [0, 1], [0, 2], [0, 3]],
            [[0, 3], [0, 2], [1, 2], [1, 1]],
            [[2, 0], [2, 1], [2, 2], [2, 3]],
            [[1, 3], [1, 2], [2, 2], [2, 3]],
            [[2, 0], [2, 1], [1, 1], [1, 0]],
            [[0, 0], [1, 1], [1, 2], [2, 2]],
            [[0, 0], [0, 1], [0, 2], [1, 2], [1, 1]],
            [[2, 2], [1, 2], [1, 1], [0, 1], [0, 0]],
        ];
        foreach (int[][] path in paths)
        {
            Trace(viewModel, path);
            viewModel.EndDragSelection();
        }

        if (paused)
        {
            viewModel.PauseCommand.Execute(null);
        }
        else
        {
            // Leave a word mid-trace so the selected-tile style and the current word show.
            Trace(viewModel, [[2, 3], [2, 2], [2, 1], [2, 0]]);
        }

        return viewModel;
    }

    /// <summary>
    /// Creates a Daily's game screen waiting on Ready?.
    /// </summary>
    /// <returns>The view model.</returns>
    public static GameViewModel DailyReady()
    {
        GameViewModel viewModel = NewGame(NullFxService.Instance, out _, GameSetup.Daily(GameMode.Standard, new DateOnly(2026, 11, 16)), waitForBoard: false);
        RenderHost.PumpUntil(() => viewModel.IsAwaitingReady, "the Daily's Ready?");
        return viewModel;
    }

    /// <summary>
    /// Creates a fresh Standard round on the STAR/ENIL/TOPS/DQuER board, with nothing found yet. Words of three
    /// letters or more are valid; shorter ones are too short.
    /// </summary>
    /// <param name="effects">The effects service the round raises its events on.</param>
    /// <param name="engine">The game engine mock, to change how words are judged.</param>
    /// <param name="setup">The round's setup; Standard Tournament by default. Casual and hinted setups know <see cref="BoardWords"/>.</param>
    /// <param name="letters">
    /// The board, row by row, to play instead of STAR/ENIL/TOPS/DQuER; <see cref="BlockedSquare"/> marks a blocked square.
    /// </param>
    /// <param name="waitForBoard">Whether to wait for the board to show (a Daily waiting on Ready? shows none).</param>
    /// <returns>The view model; dispose it to stop its timer.</returns>
    public static GameViewModel NewGame(IFxService effects, out Mock<IGameEngine> engine, GameSetup? setup = null, string[][]? letters = null, bool waitForBoard = true)
    {
        letters ??=
        [
            ["S", "T", "A", "R"],
            ["E", "N", "I", "L"],
            ["T", "O", "P", "S"],
            ["D", "Qu", "E", "R"],
        ];
        BoardCell[][] cells = letters
            .Select((row, r) => row.Select((letter, c) => letter == BlockedSquare ? new BoardCell(string.Empty, r, c, isBlocked: true) : new BoardCell(letter, r, c)).ToArray())
            .ToArray();
        int tileCount = cells.Sum(row => row.Length);
        GameSetup played = setup ?? GameSetup.Tournament(GameMode.Standard);
        var round = new GameRound(new GameBoard(cells), played) { TotalPossibleWords = 96 };
        if (GameEngine.SolvesAtStart(played))
        {
            round.AllPossibleWords = BoardWords;
            round.TotalPossibleWords = BoardWords.Count;
        }

        engine = new Mock<IGameEngine>();
        engine.Setup(e => e.StartRound(It.IsAny<GameSetup>())).Returns(round);
        engine.SetupGet(e => e.CurrentRound).Returns(round);
        engine.Setup(e => e.SubmitWord(It.IsAny<string>())).Returns((string word) =>
        {
            int points = word.Length >= 5 ? 2 : 1;
            WordResult result = word.Length < 3
                ? new WordResult(word, WordStatus.TooShort, 0)
                : new WordResult(word, WordStatus.Valid, points);
            round.AddWordResult(result);
            return result;
        });
        var session = new Mock<IGameSession>();
        session.SetupGet(s => s.CurrentSetup).Returns(played);
        engine.Setup(e => e.PauseRound()).Callback(() => round.State = GameRoundState.Paused);
        engine.Setup(e => e.ResumeRound()).Callback(() => round.State = GameRoundState.Playing);
        var audio = new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock };

        var viewModel = new GameViewModel(
            engine.Object,
            Navigation(),
            new Mock<IAchievementService>().Object,
            new Mock<IAchievementRepository>().Object,
            new Mock<IHighScoreService>().Object,
            new Mock<IStatisticsService>().Object,
            audio.Object,
            session.Object,
            new ToastService(audio.Object),
            effects,
            Daily(),
            NullLogger<GameViewModel>.Instance);
        if (waitForBoard)
        {
            // A Daily waits on Ready?: pressed here, as a player would, so the board shows.
            RenderHost.PumpUntil(() => viewModel.IsAwaitingReady || viewModel.Tiles.Count == tileCount, "the game board or Ready?");
            if (viewModel.IsAwaitingReady)
            {
                viewModel.ReadyCommand.Execute(null);
            }

            RenderHost.PumpUntil(() => viewModel.Tiles.Count == tileCount, "the game board");
        }

        return viewModel;
    }

    /// <summary>
    /// Traces a path of tiles on a game board, as a drag would, without releasing it.
    /// </summary>
    /// <param name="viewModel">The game.</param>
    /// <param name="path">The tiles as (row, column) pairs.</param>
    public static void Trace(GameViewModel viewModel, int[][] path)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(path);
        TileViewModel TileAt(int[] cell) => viewModel.Tiles.Single(t => t.Row == cell[0] && t.Column == cell[1]);

        viewModel.BeginDragSelection(TileAt(path[0]));
        foreach (int[] cell in path.Skip(1))
        {
            viewModel.ExtendDragSelection(TileAt(cell));
        }
    }

    /// <summary>
    /// Creates the statistics view model with lifetime totals.
    /// </summary>
    /// <returns>The view model.</returns>
    public static StatisticsViewModel Statistics()
    {
        var service = new Mock<IStatisticsService>();
        service.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics
        {
            TotalRoundsPlayed = 37,
            TotalScore = 4210,
            HighestRoundScore = 212,
            TotalWordsFound = 1184,
            LongestWordEver = "QUARTZITE",
            BestCompletionPercentage = 61.4,
            TotalPlayTime = new TimeSpan(2, 3, 9),
        });
        service.Setup(s => s.GetStatisticsAsync(PlayStyle.Daily, null)).ReturnsAsync(new GameStatistics
        {
            TotalRoundsPlayed = 12,
            RankedRoundsPlayed = 12,
            TotalScore = 1032,
            HighestRoundScore = 131,
            TotalWordsFound = 341,
            LongestWordEver = "STRAINER",
            BestCompletionPercentage = 48.8,
            TotalPlayTime = new TimeSpan(0, 38, 0),
        });
        var viewModel = new StatisticsViewModel(service.Object, Navigation(), NullLogger<StatisticsViewModel>.Instance);
        RenderHost.PumpUntil(() => viewModel.LoadTask.IsCompleted, "statistics");
        return viewModel;
    }

    /// <summary>
    /// Creates the statistics view model whose statistics couldn't be read.
    /// </summary>
    /// <returns>The view model.</returns>
    public static StatisticsViewModel StatisticsThatFailed()
    {
        var service = new Mock<IStatisticsService>();
        service.Setup(s => s.GetStatisticsAsync()).ThrowsAsync(new InvalidOperationException("database locked"));
        return new StatisticsViewModel(service.Object, Navigation(), NullLogger<StatisticsViewModel>.Instance);
    }

    /// <summary>
    /// Creates the high scores view model with eight Standard scores.
    /// </summary>
    /// <returns>The view model.</returns>
    public static HighScoresViewModel HighScores()
    {
        int[] scores = [212, 187, 164, 151, 139, 122, 108, 96];
        string[] longest = ["QUARTZITE", "STRAINER", "LATRINES", "RETAINS", "TRAINEES", "SALTIER", "INSERT", "STAIN"];
        List<HighScoreEntry> entries = scores.Select((score, i) => new HighScoreEntry
        {
            Score = score,
            WordsFound = 30 + (i * 3),
            LongestWord = longest[i],
            CompletionPercentage = 61.4 - (i * 4.2),
            GameMode = GameMode.Standard,
            TimerDuration = TimeSpan.FromMinutes(3),
            AchievedAt = new DateTime(2026, 10, 19 - i, 20, 30, 0, DateTimeKind.Utc),
        }).ToList();
        var service = new Mock<IHighScoreService>();
        service.Setup(s => s.GetTopScoresAsync(It.IsAny<HighScoreTable>(), It.IsAny<int>())).ReturnsAsync([]);
        service.Setup(s => s.GetTopScoresAsync(HighScoreTable.Tournament(GameMode.Standard), It.IsAny<int>())).ReturnsAsync(entries);

        // The Seeded table: the same rows played from board codes, each keeping its seed.
        List<HighScoreEntry> seeded = [.. entries.Select((entry, i) => new HighScoreEntry
        {
            Score = entry.Score,
            WordsFound = entry.WordsFound,
            LongestWord = entry.LongestWord,
            CompletionPercentage = entry.CompletionPercentage,
            GameMode = entry.GameMode,
            TimerDuration = entry.TimerDuration,
            AchievedAt = entry.AchievedAt,
            Seed = new Core.Random.BoardSeed(unchecked(0x9E3779B97F4A7C15UL * (ulong)(i + 1))).Code,
        })];
        service.Setup(s => s.GetTopScoresAsync(HighScoreTable.Seeded(GameMode.Standard), It.IsAny<int>())).ReturnsAsync(seeded);
        var viewModel = new HighScoresViewModel(service.Object, Daily(), Navigation(), NullLogger<HighScoresViewModel>.Instance);
        RenderHost.PumpUntil(() => viewModel.Scores.Count == entries.Count, "high scores");
        return viewModel;
    }

    private static DailyResult DailyAttempt(GameMode board, DailyOutcome outcome, int score, int found, int total, string longest) => new(
        DailyDate,
        board,
        Core.Daily.DailySeed.For(DailyDate, board),
        outcome,
        score,
        found,
        total,
        longest,
        new DateTime(2026, 10, 20, 17, 0, 0, DateTimeKind.Utc),
        new DateTime(2026, 10, 20, 17, 3, 0, DateTimeKind.Utc));

    private static GameRound ScreenRound(GameSetup setup, params string[] found)
    {
        BoardCell[][] cells = Enumerable.Range(0, 4)
            .Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell(((char)('A' + ((r * 4) + c))).ToString(), r, c)).ToArray())
            .ToArray();
        var round = new GameRound(new GameBoard(cells), setup) { AllPossibleWords = BoardWords, TotalPossibleWords = BoardWords.Count, BoardSeed = setup.BoardSeed ?? ExampleSeed };
        foreach (string word in found)
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, word.Length - 2));
        }

        return round;
    }

    private static UserControl View(UserControl view, object viewModel)
    {
        view.DataContext = viewModel;
        return view;
    }

    // Runs a screen's confetti and turning glow on a clock that never moves, so captures and readings don't depend on
    // timing.
    private static UserControl Held(UserControl view)
    {
        Baffleword.Fx.Avalonia.FxLayer.SetTimeProvider(view, new SteppedClock());
        return view;
    }

    // The dialogs scale in and the results' banners and streak chip pop in: these screens are judged once every entrance
    // animation (the longest takes half a second) has finished.
    private static void Settle(Window window) => Settle(window, null);

    private static void Settle(Window window, Action<Window>? then)
    {
        then?.Invoke(window);
        RenderHost.SettleUntilStill(window, SettleTime);
    }

    // The field guide's animation decodes on a worker thread: the page is judged with it on show.
    private static void ShowPreview(Window window) => RenderHost.PumpUntil(
        () => RenderHost.FindAll<BossSprite>(window, sprite => sprite.LastPlacement is not null).Count > 0, "the field guide's animation");

    private static void ExpandMissedWords(Window window)
    {
        RenderHost.Find<Expander>(window).IsExpanded = true;
        RenderHost.Pump(6);
        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window);
        scroller.Offset = new Vector(0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height));
        RenderHost.Pump(6);
    }

    private static void ScrollToMiddle(Window window)
    {
        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window, s => s.Extent.Height > s.Viewport.Height);
        scroller.Offset = new Vector(0, (scroller.Extent.Height - scroller.Viewport.Height) * 0.45);
        RenderHost.Pump(6);
    }
}
