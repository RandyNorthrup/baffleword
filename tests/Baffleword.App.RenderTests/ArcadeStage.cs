// <copyright file="ArcadeStage.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Baffleword.App.Effects;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Audio;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

/// <summary>
/// The Arcade screens built for render tests: the real hub and game screen over the real progress and economy services
/// (their stores in memory), the shipped sprite sheets, a word list the test fills, a manual clock and an effects
/// service whose broadcaster the screens join.
/// </summary>
internal sealed class ArcadeStage
{
    /// <summary>
    /// The shipped catalog's worlds (ids, names, looks, order, colors and stars to unlock as arcade.json has them), except
    /// that the first world has two short levels that a word or two clear, with a Gold tile and a wildcard on every board.
    /// </summary>
    public const string StageCatalog = """
        {
          "schemaVersion": 1,
          "worlds": [
            { "id": "meadow", "name": "Verdant Meadow", "lookId": "verdant-meadow", "order": 1, "color": "#3FAE5A", "starsToUnlock": 0,
              "levels": [
                { "number": 1, "board": "Standard", "seconds": 90, "stars": [100, 400, 9000],
                  "spawns": [{ "modifier": "gold", "chance": 1.0, "maximum": 1 }, { "modifier": "wildcard", "chance": 1.0, "maximum": 1 }] },
                { "number": 2, "board": "Standard", "seconds": 90, "stars": [100, 400, 9000] }
              ] },
            { "id": "glacier", "name": "Glacier Peaks", "lookId": "glacier-peaks", "order": 2, "color": "#5EC8E8", "starsToUnlock": 18 },
            { "id": "caldera", "name": "Ember Caldera", "lookId": "ember-caldera", "order": 3, "color": "#E8622A", "starsToUnlock": 36 },
            { "id": "storm", "name": "Storm Coast", "lookId": "storm-coast", "order": 4, "color": "#2E5FA8", "starsToUnlock": 54 },
            { "id": "sands", "name": "Shifting Sands", "lookId": "shifting-sands", "order": 5, "color": "#D9A441", "starsToUnlock": 72 },
            { "id": "foundry", "name": "Clockwork Foundry", "lookId": "clockwork-foundry", "order": 6, "color": "#9A6B3C", "starsToUnlock": 90 },
            { "id": "library", "name": "Arcane Library", "lookId": "arcane-library", "order": 7, "color": "#7A4FC9", "starsToUnlock": 108 },
            { "id": "void", "name": "Starfall Void", "lookId": "starfall-void", "order": 8, "color": "#2A1B4A", "starsToUnlock": 126 },
            { "id": "neon", "name": "Neon Arcade", "lookId": "neon-arcade", "order": 9, "color": "#FF2BD6", "starsToUnlock": 144 },
            { "id": "jungle", "name": "Emerald Jungle", "lookId": "emerald-jungle", "order": 10, "color": "#0F7A4A", "starsToUnlock": 162 }
          ],
          "endless": { "board": "Standard", "startSeconds": 60, "maximumSeconds": 90, "secondsForWords": [{ "length": 3, "seconds": 2 }], "waveSeconds": 60, "drainPerWave": 0.15, "maximumDrain": 2 },
          "tuning": {
            "combo": { "maximumSteps": 8, "stepHundredths": 25, "invalidWordSteps": 2, "windowSeconds": 4, "drainSeconds": 1, "warmSteps": 3, "hotSteps": 6 },
            "fever": { "multiplier": 2, "wordLength": 7, "seconds": 10 },
            "slowedClockRate": 0.5, "pointsPerTournamentPoint": 100, "rarityPointsPerTierSquared": 10,
            "tiles": { "clockSeconds": 5, "coinTileCoins": 10, "gemFullBankCoins": 25, "maximumIceLayers": 3, "vineSpreadSeconds": 8, "vineMaximumShare": 0.65, "overgrownClearShare": 0.6, "avalancheTiles": 5, "bombFuseSeconds": 10, "bombFastSeconds": 3, "bombFastRate": 2, "bombDefusePoints": 200, "bombPenaltySeconds": 5, "bombChainSeconds": 0.3, "bombCloseCallSeconds": 1, "chainReactionBombs": 3, "explosionRunBombs": 9, "lavaBurnSeconds": 6, "burnSeconds": 2, "ashClearTiles": 6, "lightningChargeSeconds": 10, "lightningChainPoints": 50, "longChainTiles": 5, "stunSeconds": 3, "pearlSeconds": 8, "drainWordLength": 5, "freshFlipSeconds": 10, "flippedTileWordTiles": 3, "spinnerSeconds": 3, "fadeSeconds": 4 },
            "weather": { "announceSeconds": 2, "goldenHourSeconds": 10, "goldenHourCoinChance": 0.3, "blizzardSeconds": 12, "blizzardFrostSeconds": 3, "eruptionSeconds": 4, "eruptionBombs": 3, "thunderstormSeconds": 6, "thunderstormFewestStrikes": 2, "thunderstormMostStrikes": 4, "windGustSeconds": 1, "floodSeconds": 36, "floodRiseSeconds": 12, "turnAnnounceSeconds": 3, "boardTurnSeconds": 1 }
          },
          "economy": {
            "startingCoins": 100, "coinsPerStar": 10, "endlessPointsPerCoin": 500, "stackCap": 5, "loadoutSlots": 3,
            "shop": { "stock": 3, "dealPercentOff": 40, "dealRounding": 5 },
            "consumables": [
              { "id": "slow-mo", "name": "Slow-mo", "effect": "slowMo", "seconds": 15, "price": 60, "icon": "slow_mo", "description": "The clock runs at half speed for 15 seconds." },
              { "id": "clock-freeze", "name": "Clock Freeze", "effect": "clockFreeze", "seconds": 10, "price": 80, "icon": "clock_freeze", "description": "The clock stops for 10 seconds." },
              { "id": "plus-15", "name": "+15 s", "effect": "addTime", "seconds": 15, "price": 50, "icon": "plus_15s_no_text", "description": "Adds 15 seconds to the clock." },
              { "id": "shake", "name": "Shake", "effect": "shake", "seconds": 0, "price": 40, "icon": "shake", "description": "Rolls every plain tile again." },
              { "id": "hint", "name": "Hint", "effect": "hint", "seconds": 0, "price": 30, "icon": "hint", "description": "Lights the path of the best word left." }
            ]
          }
        }
        """;

    private static readonly Lazy<SpriteLibrary> _sprites = new(() => ArcadeSprites.Load(NullLogger.Instance));

    public ArcadeStage(ArcadeLaunchRequest? launch = null, IEnumerable<KeyValuePair<string, int>>? bank = null, int coins = 240, ArcadeCatalog? catalog = null)
    {
        Catalog = catalog ?? ArcadeCatalog.Parse(StageCatalog, ModifierCatalog.Default);
        Progress = new ArcadeProgressService(Catalog, ProgressStore, Clock);
        Economy = new ArcadeEconomyService(Catalog.Economy, EconomyStore, Clock);
        EconomyStore.State = new ArcadeEconomyState
        {
            Coins = coins,
            Bank = (bank ?? [new("slow-mo", 2), new("hint", 3), new("shake", 1)]).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
        };
        Launch.Request(launch ?? ArcadeLaunchRequest.LevelRun("meadow", Seed));
        Audio.Setup(audio => audio.SoundEffects).Returns(new Mock<ISoundEffectPlayer>().Object);
        Achievements.Setup(service => service.RecordEvent(It.IsAny<string>(), It.IsAny<long>())).Returns(Array.Empty<Achievement>());
        Achievements.Setup(service => service.RecordBest(It.IsAny<string>(), It.IsAny<long>())).Returns(Array.Empty<Achievement>());
        Broadcaster = new FxBroadcaster(Effects);
    }

    /// <summary>Gets the seed every staged run plays on.</summary>
    public static BoardSeed Seed { get; } = new(42);

    /// <summary>Gets the shipped sprite sheets, loaded once.</summary>
    public static SpriteLibrary Sprites => _sprites.Value;

    public ArcadeCatalog Catalog { get; }

    public SteppedClock Clock { get; } = new();

    public StageProgressStore ProgressStore { get; } = new();

    public StageEconomyStore EconomyStore { get; } = new();

    public ArcadeProgressService Progress { get; }

    public ArcadeEconomyService Economy { get; }

    public ArcadeLaunch Launch { get; } = new();

    public TrieDictionaryProvider Words { get; } = new();

    public FxService Effects { get; } = new();

    public FxBroadcaster Broadcaster { get; }

    public Mock<INavigationService> Navigation { get; } = new();

    public Mock<IAudioManager> Audio { get; } = new() { DefaultValue = DefaultValue.Mock };

    public Mock<IAchievementService> Achievements { get; } = new();

    public Mock<IEffectsSettings> EffectsSettings { get; } = new();

    /// <summary>Gets or sets where the intro cards seen are kept; with none, no intro card shows.</summary>
    public IIntroCardStore? IntroCards { get; set; }

    /// <summary>
    /// Gets the stage's catalog with another spawn table and a weather schedule on its first level, and Torch and Shears
    /// in its shop.
    /// </summary>
    /// <param name="spawns">The spawn table, as arcade.json writes it.</param>
    /// <param name="weather">The weather schedule, as arcade.json writes it.</param>
    /// <returns>The catalog.</returns>
    public static ArcadeCatalog WithSpawns(string spawns, string weather) => WithSpawns(spawns + ", \"weather\": " + weather);

    /// <summary>
    /// Gets the stage's catalog with another spawn table on its first level, and the consumables in its shop.
    /// </summary>
    /// <param name="spawns">The spawn table, as arcade.json writes it.</param>
    /// <returns>The catalog.</returns>
    public static ArcadeCatalog WithSpawns(string spawns)
    {
        const string First = """[{ "modifier": "gold", "chance": 1.0, "maximum": 1 }, { "modifier": "wildcard", "chance": 1.0, "maximum": 1 }]""";
        const string Clearers = """
            ,
                          { "id": "torch", "name": "Torch", "effect": "meltIce", "seconds": 0, "price": 60, "icon": "torch", "description": "Melts every frozen tile at once." },
                          { "id": "shears", "name": "Shears", "effect": "cutVines", "seconds": 0, "price": 60, "icon": "shears", "description": "Cuts every vine at once." },
                          { "id": "anchor", "name": "Anchor", "effect": "anchor", "seconds": 20, "price": 50, "icon": "anchor", "description": "Holds every tile still for 20 seconds: no turns, shifts or gusts." },
                          { "id": "hammer", "name": "Hammer", "effect": "hammer", "seconds": 0, "price": 50, "icon": "hammer", "description": "Smashes an Ash, stone or frozen tile you pick." },
                          { "id": "wild", "name": "Wild", "effect": "wild", "seconds": 0, "price": 90, "icon": "wild", "description": "Makes a plain tile you pick a wildcard." },
                          { "id": "lightning-rod", "name": "Lightning Rod", "effect": "lightningRod", "seconds": 0, "price": 60, "icon": "lightning_rod", "description": "The next storm strikes only the 2 to 4 tiles you pick." }
            """;
        const string LastConsumable = """
            "description": "Lights the path of the best word left." }
            """;
        string json = StageCatalog
            .Replace(First, spawns, StringComparison.Ordinal)
            .Replace(LastConsumable, LastConsumable + Clearers, StringComparison.Ordinal);
        return ArcadeCatalog.Parse(json, ModifierCatalog.Default);
    }

    /// <summary>
    /// Builds the hub, its progress loaded.
    /// </summary>
    /// <param name="onboarding">The Arcade primer's memory, when the hub shows it.</param>
    /// <returns>The view, its view model its data context.</returns>
    public ArcadeHubView Hub(IOnboarding? onboarding = null)
    {
        var hub = new ArcadeHubViewModel(Progress, Economy, Launch, Navigation.Object, NullLogger<ArcadeHubViewModel>.Instance, HeadlessTestApp.Looks, onboarding);
        hub.Initialization.GetAwaiter().GetResult();
        return new ArcadeHubView { DataContext = hub };
    }

    /// <summary>
    /// Builds the game screen with its run started, the sprite sheets and the effects in its scope.
    /// </summary>
    /// <returns>The view, its view model its data context.</returns>
    public ArcadeGameView Game()
    {
        var game = new ArcadeGameViewModel(
            Launch,
            Progress,
            Economy,
            Achievements.Object,
            new Mock<IAchievementRepository>().Object,
            new Mock<IToastService>().Object,
            Words,
            new BoardSolver(Words, NullLogger<BoardSolver>.Instance),
            Navigation.Object,
            Audio.Object,
            Effects,
            EffectsSettings.Object,
            Clock,
            NullLogger<ArcadeGameViewModel>.Instance,
            IntroCards,
            Sprites);

        // A level's sprite packs decode on a worker thread, so the start needs the dispatcher to run.
        RenderHost.PumpUntil(() => game.Initialization.IsCompleted, "the Arcade run to start", TimeSpan.FromSeconds(30));
        game.Initialization.GetAwaiter().GetResult();
        var view = new ArcadeGameView { DataContext = game };
        ArcadeScope.SetSprites(view, Sprites);
        FxScope.SetBroadcaster(view, Broadcaster);
        return view;
    }

    /// <summary>
    /// Traces a straight run of three plain tiles as a new word (its letters added to the word list).
    /// </summary>
    /// <param name="game">The game.</param>
    /// <returns>The tiles traced.</returns>
    public ArcadeTileViewModel[] TraceFreshWord(ArcadeGameViewModel game)
    {
        ArcadeTileViewModel[] run = FreshRun(game);
        Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);
        game.BeginDragSelection(run[0]);
        foreach (ArcadeTileViewModel tile in run.Skip(1))
        {
            game.ExtendDragSelection(tile);
        }

        game.EndDragSelection();
        return run;
    }

    /// <summary>
    /// Lets play time pass in ticks.
    /// </summary>
    /// <param name="game">The game.</param>
    /// <param name="time">How long.</param>
    public void PlayFor(ArcadeGameViewModel game, TimeSpan time)
    {
        TimeSpan step = TimeSpan.FromMilliseconds(250);
        for (TimeSpan passed = TimeSpan.Zero; passed < time; passed += step)
        {
            Clock.Advance(step);
            game.OnClockTickAsync().GetAwaiter().GetResult();
        }
    }

    private static ArcadeTileViewModel[] FreshRun(ArcadeGameViewModel game)
    {
        ArcadeSession session = game.Session!;
        int length = session.Rules.MinimumWordLength;
        IEnumerable<(int Row, int Column)[]> runs = Enumerable.Range(0, session.Board.Rows)
            .SelectMany(row => Enumerable.Range(0, session.Board.Columns - length + 1).Select(col => Enumerable.Range(0, length).Select(i => (row, col + i)).ToArray()))
            .Concat(Enumerable.Range(0, session.Board.Columns)
                .SelectMany(col => Enumerable.Range(0, session.Board.Rows - length + 1).Select(row => Enumerable.Range(0, length).Select(i => (row + i, col)).ToArray())));
        string[] found = [.. session.Words.Select(word => word.Word)];
        return runs
            .Select(run => run.Select(square => game.Tiles.Single(tile => tile.Row == square.Row && tile.Column == square.Column && !tile.IsBursting)).ToArray())
            .First(run => run.All(tile => !tile.IsWildcard && !tile.IsBlocked) && !found.Contains(string.Concat(run.Select(tile => tile.Face))));
    }
}
