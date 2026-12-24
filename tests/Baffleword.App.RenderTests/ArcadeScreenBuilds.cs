// <copyright file="ArcadeScreenBuilds.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Baffleword.App.Effects;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Avalonia;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

/// <summary>
/// The Arcade screens as the screen gates and captures show them: the hub with some progress, a level being played
/// (a word found, a Gold tile and a wildcard on the board), Endless with its clock slowed, a cleared level, the shop (an
/// offer to buy and two shown dimmed) and the pause menu. The skins and the board's motion run on a held clock, so every
/// capture is the same.
/// </summary>
internal static class ArcadeScreenBuilds
{
    /// <summary>A spawn table of the hazards: three frozen tiles and a vine.</summary>
    public const string HazardSpawns = """[{ "modifier": "frozen", "chance": 1.0, "maximum": 3, "charges": 3 }, { "modifier": "vine", "chance": 1.0, "maximum": 1 }]""";

    /// <summary>
    /// Builds the hub after a few levels and an Endless run, on the shipped catalog: its worlds and levels as the game
    /// lists them.
    /// </summary>
    /// <returns>The view.</returns>
    public static Control Hub()
    {
        var stage = new ArcadeStage(catalog: ArcadeCatalog.Default);
        stage.ProgressStore.Seed(new ArcadeLevelRecord("meadow", 1, 3, 2400, 2, 2, DateTime.UtcNow));
        stage.ProgressStore.Seed(new ArcadeLevelRecord("meadow", 2, 2, 2100, 1, 1, DateTime.UtcNow));
        stage.ProgressStore.Seed(new ArcadeLevelRecord("meadow", 3, 1, 1300, 3, 1, DateTime.UtcNow));
        stage.ProgressStore.Runs.Add(new ArcadeRunRecord
        {
            Mode = ArcadeMode.Endless,
            Seed = ArcadeStage.Seed,
            Outcome = ArcadeRunOutcome.TimeUp,
            Score = 6350,
            PlayTime = TimeSpan.FromSeconds(214),
            StartedAtUtc = DateTime.UtcNow,
            FinishedAtUtc = DateTime.UtcNow,
        });
        return Held(stage.Hub());
    }

    /// <summary>
    /// Builds the Arcade hub with the primer showing, as before a new player's first run.
    /// </summary>
    /// <returns>The view.</returns>
    public static Control Primer()
    {
        var stage = new ArcadeStage(catalog: ArcadeCatalog.Default);
        ArcadeHubView view = stage.Hub(new Onboarding(new Mock<Core.Repositories.ISettingsRepository>().Object, NullLogger<Onboarding>.Instance));
        var hub = (ArcadeHubViewModel)view.DataContext!;
        hub.PlayEndlessCommand.Execute(null);
        RenderHost.PumpUntil(() => hub.ShowPrimer, "the Arcade primer");
        return Held(view);
    }

    /// <summary>
    /// Builds a level being played, a word just found.
    /// </summary>
    /// <returns>The view.</returns>
    public static Control Game()
    {
        var stage = new ArcadeStage();
        ArcadeGameView view = stage.Game();
        var game = (ArcadeGameViewModel)view.DataContext!;
        stage.TraceFreshWord(game);
        stage.PlayFor(game, TimeSpan.FromSeconds(7));
        return Held(view);
    }

    /// <summary>
    /// Builds an Endless run with Slow-mo on.
    /// </summary>
    /// <returns>The view.</returns>
    public static Control Endless()
    {
        var stage = new ArcadeStage(ArcadeLaunchRequest.Endless(ArcadeStage.Seed));
        ArcadeGameView view = stage.Game();
        var game = (ArcadeGameViewModel)view.DataContext!;
        game.Slots.Single(slot => slot.Name == "Slow-mo").UseCommand.Execute(null);
        stage.PlayFor(game, TimeSpan.FromSeconds(4));
        return Held(view);
    }

    /// <summary>
    /// Builds a level just cleared, its result card showing.
    /// </summary>
    /// <returns>The view.</returns>
    public static Control LevelComplete() => Held(Cleared(new ArcadeStage()).View);

    /// <summary>
    /// Builds the shop after the first level, with 50 coins and the bank holding all the Hints it keeps: Slow-mo (60
    /// coins) and Hint show dimmed with their reasons, and the +15 s deal is there to buy.
    /// </summary>
    /// <param name="catalog">The catalog to stock the shop from, or the stage catalog by default.</param>
    /// <returns>The view.</returns>
    public static Control Shop(ArcadeCatalog? catalog = null)
    {
        (ArcadeGameView view, ArcadeGameViewModel game) = Cleared(new ArcadeStage(catalog: catalog, bank: [new("slow-mo", 2), new("hint", 5), new("shake", 1)], coins: 40));
        game.ContinueCommand.Execute(null);
        return Held(view);
    }

    /// <summary>
    /// Builds a level that ran out below its target, ending the run: its result card.
    /// </summary>
    /// <returns>The view.</returns>
    public static Control LevelFailed()
    {
        var stage = new ArcadeStage();
        ArcadeGameView view = stage.Game();
        stage.PlayFor((ArcadeGameViewModel)view.DataContext!, TimeSpan.FromSeconds(101));
        return Held(view);
    }

    /// <summary>
    /// Builds an Endless run that ran out with no word found, below the best: its result card.
    /// </summary>
    /// <returns>The view.</returns>
    public static Control EndlessOver()
    {
        var stage = new ArcadeStage(ArcadeLaunchRequest.Endless(ArcadeStage.Seed));
        ArcadeGameView view = stage.Game();
        stage.PlayFor((ArcadeGameViewModel)view.DataContext!, TimeSpan.FromSeconds(70));
        return Held(view);
    }

    /// <summary>
    /// Builds an Endless run that beat the best Endless score: the trophy stage, headed "New Endless Best!".
    /// </summary>
    /// <returns>The view.</returns>
    public static Control EndlessBest()
    {
        var stage = new ArcadeStage(ArcadeLaunchRequest.Endless(ArcadeStage.Seed));
        ArcadeGameView view = stage.Game();
        var game = (ArcadeGameViewModel)view.DataContext!;
        stage.TraceFreshWord(game);
        stage.TraceFreshWord(game);
        stage.PlayFor(game, TimeSpan.FromSeconds(120));
        return Held(view);
    }

    /// <summary>
    /// Builds Verdant Meadow cleared, both of its staged levels played: the trophy stage, headed "Verdant Meadow
    /// Cleared!".
    /// </summary>
    /// <returns>The view.</returns>
    public static Control WorldCleared()
    {
        var stage = new ArcadeStage();
        (ArcadeGameView view, ArcadeGameViewModel game) = Cleared(stage);
        game.ContinueCommand.Execute(null);
        game.NextLevelCommand.Execute(null);
        RenderHost.PumpUntil(() => game.IsPlaying, "the second level");
        stage.TraceFreshWord(game);
        stage.TraceFreshWord(game);
        stage.PlayFor(game, TimeSpan.FromSeconds(91));
        return Held(view);
    }

    /// <summary>
    /// Builds a level whose tiles the player hasn't met: the first of its intro cards (the Frozen tile's, the longest)
    /// over the board, before the clock runs.
    /// </summary>
    /// <returns>The view.</returns>
    public static Control IntroCard()
    {
        var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns(HazardSpawns)) { IntroCards = new StageIntroCardStore() };
        return Held(stage.Game());
    }

    /// <summary>Shows a discovered creature entry in the campaign journal.</summary>
    /// <returns>The journal.</returns>
    public static Control Tileopedia()
    {
        var discoveries = new StageIntroCardStore();
        discoveries.Seen.Add("giant-octopus");
        var journal = new TileopediaViewModel(discoveries, Screens.Navigation(), sprites: ArcadeStage.Sprites) { Group = 2, Filter = "octopus" };
        var view = new TileopediaView { DataContext = journal };
        ArcadeScope.SetSprites(view, ArcadeStage.Sprites);
        return view;
    }

    /// <summary>Shows a seeded Weekly Gauntlet with its challenge targets.</summary>
    /// <returns>The playing board.</returns>
    public static Control Weekly()
    {
        ArcadeChallenge challenge = ArcadeChallenge.Weekly(ArcadeCatalog.Default, new DateOnly(2026, 11, 23));
        var stage = new ArcadeStage(ArcadeLaunchRequest.ForChallenge(challenge), catalog: ArcadeCatalog.Default);
        return Held(stage.Game());
    }

    /// <summary>
    /// Builds a level paused.
    /// </summary>
    /// <returns>The view.</returns>
    public static Control Paused()
    {
        var stage = new ArcadeStage();
        ArcadeGameView view = stage.Game();
        ((ArcadeGameViewModel)view.DataContext!).PauseCommand.Execute(null);
        return Held(view);
    }

    private static (ArcadeGameView View, ArcadeGameViewModel Game) Cleared(ArcadeStage stage)
    {
        ArcadeGameView view = stage.Game();
        var game = (ArcadeGameViewModel)view.DataContext!;
        stage.TraceFreshWord(game);
        stage.TraceFreshWord(game);
        stage.PlayFor(game, TimeSpan.FromSeconds(91));
        return (view, game);
    }

    // Runs the screen's skins and board motion on a clock that never moves, so captures don't depend on timing.
    private static Control Held(Control view)
    {
        FxLayer.SetTimeProvider(view, new SteppedClock());
        return view;
    }
}
