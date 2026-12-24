// <copyright file="ArcadeTestHost.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using System.Globalization;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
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
/// Builds the Arcade screens for tests: the real progress and economy services over in-memory stores, a word list the
/// test fills, a manual clock, recorded effects and mocked navigation, sound and achievements.
/// </summary>
internal sealed class ArcadeTestHost
{
    /// <summary>A catalog with a two-level world whose targets one or two words reach, for the run's flow.</summary>
    public const string ShortWorldCatalog = """
        {
          "schemaVersion": 1,
          "worlds": [
            { "id": "meadow", "name": "Verdant Meadow", "lookId": "verdant-meadow", "order": 1, "color": "#3FAE5A", "starsToUnlock": 0,
              "levels": [
                { "number": 1, "board": "Standard", "seconds": 60, "stars": [100, 400, 9000] },
                { "number": 2, "board": "Standard", "seconds": 60, "stars": [100, 400, 9000] }
              ] },
            { "id": "glacier", "name": "Glacier Peaks", "lookId": "glacier-peaks", "order": 2, "color": "#5EC8E8", "starsToUnlock": 3 }
          ],
          "endless": { "board": "Standard", "startSeconds": 60, "maximumSeconds": 90, "secondsForWords": [{ "length": 3, "seconds": 2 }], "waveSeconds": 60, "drainPerWave": 0.1, "maximumDrain": 2 },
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
              { "id": "slow-mo", "name": "Slow-mo", "effect": "slowMo", "seconds": 15, "price": 60, "icon": "slow_mo", "description": "Slow." },
              { "id": "clock-freeze", "name": "Clock Freeze", "effect": "clockFreeze", "seconds": 10, "price": 80, "icon": "clock_freeze", "description": "Freeze." },
              { "id": "plus-15", "name": "+15 s", "effect": "addTime", "seconds": 15, "price": 50, "icon": "plus_15s_no_text", "description": "Add." },
              { "id": "shake", "name": "Shake", "effect": "shake", "seconds": 0, "price": 40, "icon": "shake", "description": "Shake." },
              { "id": "hint", "name": "Hint", "effect": "hint", "seconds": 0, "price": 30, "icon": "hint", "description": "Hint." }
            ]
          }
        }
        """;

    /// <summary>The seed every test run plays on.</summary>
    public static readonly BoardSeed Seed = new(42);

    public ArcadeTestHost(ArcadeCatalog? catalog = null, ArcadeLaunchRequest? launch = null, IEnumerable<KeyValuePair<string, int>>? bank = null)
    {
        Catalog = catalog ?? ArcadeCatalog.Default;
        Progress = new ArcadeProgressService(Catalog, ProgressStore, Clock);
        Economy = new ArcadeEconomyService(Catalog.Economy, EconomyStore, Clock);
        if (bank is not null)
        {
            EconomyStore.State = new ArcadeEconomyState { Coins = Catalog.Economy.StartingCoins, Bank = bank.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) };
        }

        Launch.Request(launch ?? ArcadeLaunchRequest.LevelRun("meadow", Seed));
        Audio.Setup(audio => audio.SoundEffects).Returns(Sounds.Object);
        Achievements.Setup(service => service.RecordEvent(It.IsAny<string>(), It.IsAny<long>())).Returns(Array.Empty<Achievement>());
        Achievements.Setup(service => service.RecordBest(It.IsAny<string>(), It.IsAny<long>())).Returns(Array.Empty<Achievement>());
        Solver = new BoardSolver(Words, NullLogger<BoardSolver>.Instance);
    }

    public ArcadeCatalog Catalog { get; }

    public ManualTimeProvider Clock { get; } = new();

    public InMemoryArcadeProgressRepository ProgressStore { get; } = new();

    public InMemoryArcadeEconomyRepository EconomyStore { get; } = new();

    public ArcadeProgressService Progress { get; }

    public ArcadeEconomyService Economy { get; }

    public ArcadeLaunch Launch { get; } = new();

    public TrieDictionaryProvider Words { get; } = new();

    public BoardSolver Solver { get; }

    public Mock<INavigationService> Navigation { get; } = new();

    public Mock<IAudioManager> Audio { get; } = new();

    public Mock<ISoundEffectPlayer> Sounds { get; } = new();

    public Mock<IAchievementService> Achievements { get; } = new();

    public Mock<IAchievementRepository> AchievementStore { get; } = new();

    public Mock<IToastService> Toasts { get; } = new();

    public Mock<IEffectsSettings> EffectsSettings { get; } = new();

    public RecordingFxService Effects { get; } = new();

    /// <summary>Gets or sets where the game remembers the intro cards seen; none (no card shows) unless a test sets it.</summary>
    public IIntroCardStore? IntroCards { get; set; }

    /// <summary>Gets or sets the sprite library whose packs a level takes; none unless a test sets it.</summary>
    public SpriteLibrary? Sprites { get; set; }

    /// <summary>Gets or sets a real navigation the game is given instead of the <see cref="Navigation"/> mock.</summary>
    public INavigationService? ScreenNavigation { get; set; }

    public static ArcadeCatalog ShortWorld() => ArcadeCatalog.Parse(ShortWorldCatalog, ModifierCatalog.Default);

    // The short world with a spawn table and a weather schedule on both its levels (a chance of 1 puts the tiles on the
    // first squares), the Torch, Shears, Defuse and Pump that clear them, Anchor and the targeted consumables, and the
    // vines' share of the board.
    public static ArcadeCatalog ShortWorld(string spawns, double vineMaximumShare = 0.65, string weather = "[]")
    {
        const string Clearers = """
            { "id": "torch", "name": "Torch", "effect": "meltIce", "seconds": 0, "price": 60, "icon": "torch", "description": "Melt." },
            { "id": "shears", "name": "Shears", "effect": "cutVines", "seconds": 0, "price": 60, "icon": "shears", "description": "Cut." },
            { "id": "defuse", "name": "Defuse", "effect": "defuse", "seconds": 0, "price": 70, "icon": "defuse", "description": "Defuse." },
            { "id": "pump", "name": "Pump", "effect": "pump", "seconds": 0, "price": 70, "icon": "pump", "description": "Drain." },
            { "id": "anchor", "name": "Anchor", "effect": "anchor", "seconds": 20, "price": 50, "icon": "anchor", "description": "Hold." },
            { "id": "wild", "name": "Wild", "effect": "wild", "seconds": 0, "price": 90, "icon": "wild", "description": "Wild." },
            { "id": "swap", "name": "Swap", "effect": "swap", "seconds": 0, "price": 60, "icon": "swap", "description": "Swap." },
            { "id": "hammer", "name": "Hammer", "effect": "hammer", "seconds": 0, "price": 50, "icon": "hammer", "description": "Smash." },
            { "id": "lightning-rod", "name": "Lightning Rod", "effect": "lightningRod", "seconds": 0, "price": 60, "icon": "lightning_rod", "description": "Rod." }
            """;
        string json = ShortWorldCatalog
            .Replace("\"stars\": [100, 400, 9000] }", "\"stars\": [100, 400, 9000], \"spawns\": " + spawns + ", \"weather\": " + weather + " }", StringComparison.Ordinal)
            .Replace("\"description\": \"Hint.\" }", "\"description\": \"Hint.\" }," + Clearers, StringComparison.Ordinal)
            .Replace("\"vineMaximumShare\": 0.65", string.Create(CultureInfo.InvariantCulture, $"\"vineMaximumShare\": {vineMaximumShare}"), StringComparison.Ordinal);
        return ArcadeCatalog.Parse(json, ModifierCatalog.Default);
    }

    // The tile on a square (not one popping as it leaves).
    public static ArcadeTileViewModel TileAt(ArcadeGameViewModel game, int row, int column) =>
        game.Tiles.Single(tile => tile.Row == row && tile.Column == column && !tile.IsBursting);

    // A straight run of three plain tiles not yet traced as a word.
    public static ArcadeTileViewModel[] FreshRun(ArcadeGameViewModel game)
    {
        IEnumerable<(int Row, int Column)[]> runs = Enumerable.Range(0, 4)
            .SelectMany(row => Enumerable.Range(0, 2).Select(column => new[] { (row, column), (row, column + 1), (row, column + 2) }))
            .Concat(Enumerable.Range(0, 4).SelectMany(column => Enumerable.Range(0, 2).Select(row => new[] { (row, column), (row + 1, column), (row + 2, column) })));
        string[] found = [.. game.Session!.Words.Select(word => word.Word)];
        return runs
            .Select(run => run.Select(square => TileAt(game, square.Row, square.Column)).ToArray())
            .First(run => run.All(tile => !tile.IsWildcard && !tile.IsBlocked) && !found.Contains(string.Concat(run.Select(tile => tile.Face))));
    }

    public static void Trace(ArcadeGameViewModel game, IReadOnlyList<ArcadeTileViewModel> tiles)
    {
        game.BeginDragSelection(tiles[0]);
        foreach (ArcadeTileViewModel tile in tiles.Skip(1))
        {
            game.ExtendDragSelection(tile);
        }

        game.EndDragSelection();
    }

    // The game screen as the container builds it: its run is still loading.
    public ArcadeGameViewModel OpenGame() => new(
        Launch,
        Progress,
        Economy,
        Achievements.Object,
        AchievementStore.Object,
        Toasts.Object,
        Words,
        Solver,
        ScreenNavigation ?? Navigation.Object,
        Audio.Object,
        Effects,
        EffectsSettings.Object,
        Clock,
        NullLogger<ArcadeGameViewModel>.Instance,
        IntroCards,
        Sprites);

    public async Task<ArcadeGameViewModel> GameAsync()
    {
        ArcadeGameViewModel game = OpenGame();
        await game.Initialization;

        // The screen publishes where each square is; effects raised by square need it.
        game.UpdateBoardLayout(new FxBoardLayout([
            .. Enumerable.Range(0, game.Rows * game.Columns)
                .Select(i => new FxRect((i % game.Columns) * 100f, (i / game.Columns) * 100f, 90f, 90f))
        ]));
        return game;
    }

    public async Task<ArcadeHubViewModel> HubAsync()
    {
        var hub = new ArcadeHubViewModel(Progress, Economy, Launch, Navigation.Object, NullLogger<ArcadeHubViewModel>.Instance);
        await hub.Initialization;
        return hub;
    }

    // Finds a straight run of three plain tiles whose letters aren't a word found yet, adds its letters to the word list,
    // and traces it.
    public ArcadeTileViewModel[] TraceFreshWord(ArcadeGameViewModel game)
    {
        ArcadeTileViewModel[] run = FreshRun(game);
        Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);
        Trace(game, run);
        return run;
    }

    // Lets play time pass in ticks, as the screen's timer would.
    public async Task PlayForAsync(ArcadeGameViewModel game, TimeSpan time)
    {
        TimeSpan step = TimeSpan.FromMilliseconds(500);
        for (TimeSpan passed = TimeSpan.Zero; passed < time; passed += step)
        {
            Clock.Advance(step);
            await game.OnClockTickAsync();
        }
    }
}
