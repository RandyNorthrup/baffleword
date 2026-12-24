// <copyright file="ArcadeIntroCardTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Arcade;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Data;
using Baffleword.Data.Repositories;
using Baffleword.Fx;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The game screen: the first time a level can bring a tile the player hasn't met, its intro card shows
/// before the clock runs, and no play time passes while it shows; closing it (its button, or Escape, which never reaches
/// the pause menu) moves to the next card or starts the clock; each card shows once, remembered across restarts on real
/// SQLite; an Endless wave that brings a new tile stops the clock for its card; "Show Intro Cards Again", opened from the
/// pause menu, reaches the run in progress; while a wave's cards are read, no play time passes
/// and a pause or a quit meanwhile wins; and a tick that starts a wave and runs the clock out ends the
/// run once, its cards read at once or held.
/// </summary>
public sealed class ArcadeIntroCardTests
{
    [Theory]
    [InlineData("frozen", "New tile")]
    [InlineData("riptide", "Weather")]
    [InlineData("mole-king", "Boss encounter")]
    [InlineData("spell-calm", "Spell-word")]
    [InlineData("visit-owl", "Visitor")]
    public void ACard_SaysWhatKindOfThingItShows(string id, string eyebrow)
    {
        IntroCardCatalog.Default.TryGet(id, out IntroCard? card).Should().BeTrue();

        new IntroCardViewModel(card!, 1, 1, () => { }).Eyebrow.Should().Be(eyebrow);
    }

    [Fact]
    public async Task ALevelsNewTiles_ShowTheirCards_BeforeTheClockRuns()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "frozen", "chance": 1, "maximum": 1 }, { "modifier": "clock", "chance": 1, "maximum": 1 }]"""))
        {
            IntroCards = new InMemoryIntroCards(),
        };
        using ArcadeGameViewModel game = await host.GameAsync();

        game.IsIntroShowing.Should().BeTrue();
        game.Intro!.Name.Should().Be("Frozen Tile");
        game.Intro.Eyebrow.Should().Be("New tile · 1 of 2");
        game.Intro.CloseText.Should().Be("Next");
        await host.PlayForAsync(game, TimeSpan.FromSeconds(5));
        game.Session!.Timer.Elapsed.Should().Be(TimeSpan.Zero, "no play time passes while a card shows");
        game.PauseCommand.CanExecute(null).Should().BeFalse("the card is the topmost layer");

        game.Intro.CloseCommand.Execute(null);
        game.Intro!.Name.Should().Be("Clock Tile");
        game.Intro.CloseText.Should().Be("Play");
        game.Intro.CloseCommand.Execute(null);

        game.IsIntroShowing.Should().BeFalse();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(2));
        game.Session.Timer.Elapsed.Should().BeGreaterThan(TimeSpan.Zero, "the clock starts once the last card closes");
        ((InMemoryIntroCards)host.IntroCards).Seen.Should().BeEquivalentTo(FrozenModifier.ModifierId, ClockModifier.ModifierId);
    }

    [Fact]
    public async Task Escape_ClosesTheCard_AndNeverOpensThePauseMenu_UntilNoCardShows()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "vine", "chance": 1, "maximum": 1 }]"""))
        {
            IntroCards = new InMemoryIntroCards(),
        };
        using ArcadeGameViewModel game = await host.GameAsync();

        game.EscapeCommand.Execute(null);
        bool pausedByTheCardsEscape = game.IsPaused;
        game.EscapeCommand.Execute(null);

        pausedByTheCardsEscape.Should().BeFalse("the card took the Escape");
        game.IsIntroShowing.Should().BeFalse();
        game.IsPaused.Should().BeTrue("with no card left, Escape pauses as before");
    }

    [Fact]
    public async Task ACardSeenBefore_DoesntShowAgain()
    {
        var cards = new InMemoryIntroCards();
        cards.Seen.Add(FrozenModifier.ModifierId);
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "frozen", "chance": 1, "maximum": 1 }]""")) { IntroCards = cards };
        using ArcadeGameViewModel game = await host.GameAsync();

        game.IsIntroShowing.Should().BeFalse();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(1));
        game.Session!.Timer.Elapsed.Should().BeGreaterThan(TimeSpan.Zero);
    }

    [Fact]
    public async Task TheCardsSeen_AreRemembered_AcrossARestart_OnRealSqlite()
    {
        string folder = Path.Combine(Path.GetTempPath(), "baffleword-app-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string connection = new SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, "baffleword.db"), Pooling = false }.ToString();
        try
        {
            using (var database = new BafflewordDatabase(connection, NullLogger<BafflewordDatabase>.Instance))
            {
                await database.InitializeAsync();
                var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "gem", "chance": 1, "maximum": 1 }]"""))
                {
                    IntroCards = new ArcadeIntroCardRepository(database),
                };
                using ArcadeGameViewModel first = await host.GameAsync();
                first.Intro!.Name.Should().Be("Gem");
                first.Intro.CloseCommand.Execute(null);
                await WaitForAsync(async () => (await host.IntroCards.LoadSeenAsync()).Contains(GemModifier.ModifierId));
            }

            using var restarted = new BafflewordDatabase(connection, NullLogger<BafflewordDatabase>.Instance);
            await restarted.InitializeAsync();
            var again = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "gem", "chance": 1, "maximum": 1 }]"""))
            {
                IntroCards = new ArcadeIntroCardRepository(restarted),
            };
            using ArcadeGameViewModel second = await again.GameAsync();

            second.IsIntroShowing.Should().BeFalse("the card was seen before the restart");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task AnEndlessWaveThatBringsANewTile_StopsTheClockForItsCard()
    {
        var host = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed)) { IntroCards = new InMemoryIntroCards() };
        foreach (string id in ArcadeCatalog.Default.Endless.Spawns.Select(spawn => spawn.ModifierId))
        {
            ((InMemoryIntroCards)host.IntroCards).Seen.Add(id);
        }

        using ArcadeGameViewModel game = await host.GameAsync();
        game.IsIntroShowing.Should().BeFalse("wave 1's tiles were met before");
        for (int i = 0; i < 4; i++)
        {
            host.TraceFreshWord(game);
        }

        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));
        TimeSpan held = game.Session!.Timer.Elapsed;
        await host.PlayForAsync(game, TimeSpan.FromSeconds(3));

        game.Session.Wave.Should().Be(2);
        game.Intro!.Name.Should().BeOneOf("Overgrown Tile", "Frozen Tile");
        game.Session.Timer.Elapsed.Should().Be(held, "the clock waits while the wave's card shows");
    }

    [Fact]
    public async Task ShowIntroCardsAgain_FromThePauseMenu_ReachesTheRunInProgress()
    {
        var cards = new InMemoryIntroCards();
        var host = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed)) { IntroCards = cards };
        foreach (string id in ArcadeCatalog.Default.Endless.Spawns.Concat(ArcadeCatalog.Default.Endless.Waves.SelectMany(wave => wave.Spawns)).Select(spawn => spawn.ModifierId))
        {
            cards.Seen.Add(id);
        }

        using ArcadeGameViewModel game = await host.GameAsync();
        game.IsIntroShowing.Should().BeFalse("every Endless tile was met before");
        game.PauseCommand.Execute(null);
        game.SettingsCommand.Execute(null);
        using SettingsViewModel settings = Settings(cards);
        settings.ShowIntroCardsAgainCommand.Execute(null);
        await WaitForAsync(() => Task.FromResult(cards.Seen.Count == 0));
        game.ResumeCommand.Execute(null);
        for (int i = 0; i < 4; i++)
        {
            host.TraceFreshWord(game);
        }

        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));

        // Every card shows again, so wave 2 brings the cards of all its tiles, from the catalog's first.
        IReadOnlyList<IntroCard> expected = IntroCardCatalog.Default.Unseen(
            game.Session!.Rules.SpawnsFor(2).Select(spawn => spawn.ModifierId), new HashSet<string>(StringComparer.Ordinal));
        game.Session.Wave.Should().Be(2);
        game.Intro.Should().NotBeNull("the reset reached the run in progress, so wave 2's tiles show their cards");
        (game.Intro!.Name, game.Intro.Count).Should().Be((expected[0].Name, expected.Count));
    }

    [Fact]
    public async Task WhileAWavesCardsAreRead_NoPlayTimePasses_AndAPauseMeanwhileWins()
    {
        (ArcadeTestHost host, InMemoryIntroCards cards, ArcadeGameViewModel game) = await EndlessReadingWaveCardsAsync();
        using (game)
        {
            Task waveTick = await TickUntilTheCardsAreReadAsync(host, game);
            TimeSpan held = game.Session!.Timer.Elapsed;
            for (int i = 0; i < 6; i++)
            {
                host.Clock.Advance(TimeSpan.FromMilliseconds(500));
                await game.OnClockTickAsync();
            }

            TimeSpan afterTicks = game.Session.Timer.Elapsed;
            game.PauseCommand.Execute(null);
            cards.ReleaseReads();
            await waveTick;

            afterTicks.Should().Be(held, "no play time passes while the wave's cards are read");
            game.IsPaused.Should().BeTrue();
            game.Intro.Should().BeNull("the pause came first, so no card opens over the pause menu");
            game.Session.Timer.Elapsed.Should().Be(held);
        }
    }

    // Losing the window while a wave's cards are read pauses the level; the pause wins, so no card
    // opens over it and its card shows later, and no play time passes until Resume.
    [Fact]
    public async Task WhileAWavesCardsAreRead_LosingTheWindow_PausesTheLevel_AndKeepsTheClockStill()
    {
        (ArcadeTestHost host, InMemoryIntroCards cards, ArcadeGameViewModel game) = await EndlessReadingWaveCardsAsync();
        using (game)
        {
            Task waveTick = await TickUntilTheCardsAreReadAsync(host, game);
            TimeSpan held = game.Session!.Timer.Elapsed;

            game.PauseWhenInactive().Should().BeTrue();
            cards.ReleaseReads();
            await waveTick;
            host.Clock.Advance(TimeSpan.FromSeconds(3));
            await game.OnClockTickAsync();

            game.IsPaused.Should().BeTrue("the focus-loss pause survives the read");
            game.Intro.Should().BeNull("the pause came first, so no card opens over the pause menu");
            game.Session.Timer.Elapsed.Should().Be(held, "no play time passes while the player is away");
        }
    }

    // Losing the window while an intro card shows leaves the card open and the clock still.
    [Fact]
    public async Task WhileAnIntroCardShows_LosingTheWindow_KeepsTheCard_AndTheClockStill()
    {
        (ArcadeTestHost host, InMemoryIntroCards cards, ArcadeGameViewModel game) = await EndlessReadingWaveCardsAsync();
        using (game)
        {
            Task waveTick = await TickUntilTheCardsAreReadAsync(host, game);
            cards.ReleaseReads();
            await waveTick;
            game.Intro.Should().NotBeNull();
            TimeSpan held = game.Session!.Timer.Elapsed;

            bool paused = game.PauseWhenInactive();
            host.Clock.Advance(TimeSpan.FromSeconds(3));
            await game.OnClockTickAsync();

            paused.Should().BeFalse("the card already holds the clock");
            game.Intro.Should().NotBeNull("the card stays for the player to read on return");
            game.Session.Timer.Elapsed.Should().Be(held);
        }
    }

    // A pause while a wave's cards are read holds the rest of the tick that started the wave for the resume: its counters
    // count at once (its bomb's explosion, the run's first, which this catalog's Nine Lives asks for), and the Wind Gust
    // it announced shows its banner, sky and marked line as play resumes.
    [Fact]
    public async Task WhileAWavesCardsAreRead_APause_HoldsTheTicksWeatherForTheResume_AndItsCountersCount()
    {
        var cards = new InMemoryIntroCards();
        var host = new ArcadeTestHost(GustyWaveEndless(), ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed)) { IntroCards = cards };
        foreach (IntroCard card in IntroCardCatalog.Default.Cards)
        {
            cards.Seen.Add(card.Id);
        }

        using ArcadeGameViewModel game = await host.GameAsync();
        game.PauseCommand.Execute(null);
        game.SettingsCommand.Execute(null);
        game.ResumeCommand.Execute(null);
        cards.Seen.Clear();
        cards.HoldReads();

        Task waveTick = await TickUntilTheCardsAreReadAsync(host, game);
        game.PauseCommand.Execute(null);
        cards.ReleaseReads();
        await waveTick;
        bool countedWhilePaused = host.Achievements.Invocations.Any(call => call.Method.Name == nameof(IAchievementService.RecordEvent) && Equals(call.Arguments[0], ArcadeEvents.NineExplosionRuns));
        game.ResumeCommand.Execute(null);

        (game.Session!.Wave, game.Session.Explosions).Should().Be((2, 1), "the tick that started wave 2 set the bomb off");
        countedWhilePaused.Should().BeTrue("the tick's counters count at once, whatever the player does next");
        host.Achievements.Verify(service => service.RecordEvent(ArcadeEvents.NineExplosionRuns, 1), Times.Once());
        (game.Weather.IsBannerShowing, game.Weather.BannerTitle, game.Weather.Sky).Should().Be((true, "Wind Gust in 2 s", WeatherKind.WindGust));
        game.Tiles.Count(tile => tile.IsMarked).Should().Be(4, "the gust's line is marked before it blows");
    }

    // A boss level opens with the boss's intro card the first time, and with a short banner (the feedback
    // line naming the boss) once the card has been seen.
    [Fact]
    public async Task ABossLevel_OpensWithItsBossesCardTheFirstTime_AndABannerAfter()
    {
        var cards = new InMemoryIntroCards();
        var host = new ArcadeTestHost(ArcadeGameViewModelBossTests.BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed)) { IntroCards = cards };

        string? card;
        using (ArcadeGameViewModel first = await host.GameAsync())
        {
            card = first.Intro?.Name;
            first.Intro!.CloseCommand.Execute(null);
            await WaitForAsync(() => Task.FromResult(first.Intro is null));
        }

        using ArcadeGameViewModel again = await host.GameAsync();

        card.Should().Be("Mole King");
        cards.Seen.Should().Contain("mole-king");
        again.Intro.Should().BeNull("the card shows once");
        again.FeedbackText.Should().Be("Beat the Mole King before time runs out");
    }

    // A tick held over a wave's cards has already brought the board up to date when it is
    // held, so on the resume a diff of the board finds nothing to play. Its spinners' flips and its board turn's slides
    // come from the tick itself, by tile id: one long tick (a stalled frame) turns the spinner and the board at 9 s and
    // starts wave 3 at 12 s, the pause comes while wave 3's cards are read, and the resume plays both.
    [Fact]
    public async Task APausedWavesTick_ThatTurnedTheBoardAndASpinner_PlaysTheSlidesAndTheFlipOnTheResume()
    {
        var cards = new InMemoryIntroCards();
        var host = new ArcadeTestHost(TurningWaveEndless(), ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed)) { IntroCards = cards };
        foreach (IntroCard card in IntroCardCatalog.Default.Cards)
        {
            cards.Seen.Add(card.Id);
        }

        using ArcadeGameViewModel game = await host.GameAsync();
        var moves = new List<TileMove>();
        var flips = new List<int>();
        game.TileMovesPlayed += (_, e) =>
        {
            moves.AddRange(e.Moves);
            flips.AddRange(e.Flipped);
        };
        ArcadeTileViewModel spinner = game.Tiles.Single(tile => tile.IsSpinner);
        for (int i = 0; i < 17; i++)
        {
            host.Clock.Advance(TimeSpan.FromMilliseconds(500));
            await game.OnClockTickAsync();
        }

        // The spinner flipped at 3 s and 6 s; only the long tick's moves and flips count from here.
        moves.Clear();
        flips.Clear();
        game.PauseCommand.Execute(null);
        game.SettingsCommand.Execute(null);
        game.ResumeCommand.Execute(null);
        cards.Seen.Clear();
        cards.HoldReads();
        host.Clock.Advance(TimeSpan.FromSeconds(3.75));
        Task waveTick = game.OnClockTickAsync();
        bool waitedForTheCards = !waveTick.IsCompleted;
        game.PauseCommand.Execute(null);
        cards.ReleaseReads();
        await waveTick;
        waitedForTheCards.Should().BeTrue("control: the long tick waits while wave 3's cards are read");
        bool playedWhilePaused = moves.Count > 0 || flips.Count > 0;
        game.ResumeCommand.Execute(null);

        (waveTick.IsCompleted, game.Session!.Wave).Should().Be((true, 3), "the long tick started wave 3");
        playedWhilePaused.Should().BeFalse("the held tick waits for the resume");
        moves.Should().HaveCount(game.Rows * game.Columns, "the held tick's board turn slides every tile");
        flips.Should().Equal([spinner.Id], "the spinner that turned in the held tick flips on the resume");
    }

    // A pause while a wave's cards are read, on a long tick (a stalled frame) that also ended the weather, leaves no
    // weather playing after the resume: the held tick shows before the weather's particles start again, so the ended
    // storm's particles are never started and left to play out (stopping an ambient only stops its emission).
    [Fact]
    public async Task APausedWavesTick_ThatEndsTheWeather_LeavesNoParticlesAfterTheResume()
    {
        var cards = new InMemoryIntroCards();
        var host = new ArcadeTestHost(StormyWavesEndless(), ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed)) { IntroCards = cards };
        foreach (IntroCard card in IntroCardCatalog.Default.Cards)
        {
            cards.Seen.Add(card.Id);
        }

        using ArcadeGameViewModel game = await host.GameAsync();

        // Wave 2 starts at 9.75 s and brings a Thunderstorm 2 s in, from 11.75 s to 17.75 s.
        for (int i = 0; i < 35; i++)
        {
            host.Clock.Advance(TimeSpan.FromMilliseconds(500));
            await game.OnClockTickAsync();
        }

        bool storming = game.Weather.IsStorming;
        game.PauseCommand.Execute(null);
        game.SettingsCommand.Execute(null);
        game.ResumeCommand.Execute(null);
        cards.HoldReads();

        // One long tick, 17.5 s to 19.5 s, ends the storm and starts wave 3; the pause comes while its cards are read.
        host.Clock.Advance(TimeSpan.FromSeconds(2));
        Task waveTick = game.OnClockTickAsync();
        game.PauseCommand.Execute(null);
        cards.ReleaseReads();
        await waveTick;
        int before = host.Effects.CommandsOf<SetAmbientCommand>().Count;
        game.ResumeCommand.Execute(null);

        (storming, game.Session!.Wave).Should().Be((true, 3));
        host.Effects.CommandsOf<SetAmbientCommand>().Skip(before).Should().NotBeEmpty()
            .And.AllSatisfy(command => command.PresetId.Should().BeNull("the storm ended in the held tick, so no particles start"));
        game.Weather.IsStorming.Should().BeFalse();
    }

    [Fact]
    public async Task WhileAWavesCardsAreRead_AQuitWins_AndTheRunEndsOnce()
    {
        (ArcadeTestHost host, InMemoryIntroCards cards, ArcadeGameViewModel game) = await EndlessReadingWaveCardsAsync();
        using (game)
        {
            Task waveTick = await TickUntilTheCardsAreReadAsync(host, game);
            game.PauseCommand.Execute(null);
            game.QuitCommand.Execute(null);
            await WaitForAsync(() => Task.FromResult(host.ProgressStore.Runs.Count == 1));
            cards.ReleaseReads();
            await waveTick;

            game.Intro.Should().BeNull("the run was quit while its cards were read");
            host.ProgressStore.Runs.Should().ContainSingle("the tick waiting for the cards doesn't end the quit run again");
        }
    }

    [Fact]
    public void EveryCard_HasAPictureOfItsOwn_AndOnlyWordsForTheSameSpellShareOne()
    {
        IEnumerable<string> shared = IntroCardCatalog.Default.Cards
            .GroupBy(card => card.Preview, StringComparer.Ordinal)
            .Where(cards => cards.Select(card => card.Does).Distinct(StringComparer.Ordinal).Count() > 1)
            .Select(cards => $"{cards.Key}: {string.Join(", ", cards.Select(card => card.Id))}");

        shared.Should().BeEmpty();
    }

    [Theory]
    [InlineData("spinner", "spinner", null)]
    [InlineData("fading", "fading", null)]
    [InlineData("board-turn", "board-turn", null)]
    [InlineData("locked", null, "chain_lock_loop")]
    public void AMechanicDrawnWithoutASheet_ShowsADemo_AndTheRestTheirSheet(string id, string? demo, string? sheet)
    {
        IntroCardCatalog.Default.TryGet(id, out IntroCard? card).Should().BeTrue();

        var view = new IntroCardViewModel(card!, 1, 1, () => { });

        (view.Demo, view.PreviewSheet).Should().Be((demo, sheet));
    }

    [Fact]
    public async Task ATickThatStartsAWave_AndRunsTheClockOut_EndsTheRunOnce_WithItsCoinsPaid()
    {
        // No intro card store: the wave's cards are read at once.
        var host = new ArcadeTestHost(CheapCoinsEndless(), ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed));
        using ArcadeGameViewModel game = await host.GameAsync();
        int coinsBefore = host.Economy.Wallet.Coins;
        host.TraceFreshWord(game);

        host.Clock.Advance(TimeSpan.FromSeconds(90));
        await game.OnClockTickAsync();

        AssertTheRunEndedOnce(host, game, coinsBefore);
    }

    [Fact]
    public async Task ATickThatStartsAWave_AndRunsTheClockOut_WhileItsCardsAreRead_EndsTheRunOnce_WithItsCoinsPaid()
    {
        var cards = new InMemoryIntroCards();
        var host = new ArcadeTestHost(CheapCoinsEndless(), ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed)) { IntroCards = cards };
        using ArcadeGameViewModel game = await host.GameAsync();
        game.PauseCommand.Execute(null);
        game.SettingsCommand.Execute(null);
        game.ResumeCommand.Execute(null);
        cards.HoldReads();
        int coinsBefore = host.Economy.Wallet.Coins;
        host.TraceFreshWord(game);

        host.Clock.Advance(TimeSpan.FromSeconds(90));
        Task tick = game.OnClockTickAsync();
        bool waitedForTheCards = !tick.IsCompleted;
        cards.ReleaseReads();
        await tick;

        waitedForTheCards.Should().BeTrue("the tick read the wave's cards");
        AssertTheRunEndedOnce(host, game, coinsBefore);
    }

    // The short world's Endless with a bomb from the start and 9.75 s waves: the half-second tick that starts wave 2 crosses
    // into it partway, so wave 2's Wind Gust (2 s in) is announced in that tick, and the bomb's fuse runs out at its end.
    // The run's first explosion counts for Nine Lives.
    private static ArcadeCatalog GustyWaveEndless() => ArcadeCatalog.Parse(
        ArcadeTestHost.ShortWorldCatalog
            .Replace(
                "\"waveSeconds\": 60,",
                "\"waveSeconds\": 9.75, \"spawns\": [{ \"modifier\": \"bomb\", \"chance\": 1, \"maximum\": 1 }], \"waves\": [{ \"from\": 2, \"spawns\": [], \"weather\": [{ \"event\": \"wind-gust\", \"at\": 2 }] }],",
                StringComparison.Ordinal)
            .Replace("\"explosionRunBombs\": 9", "\"explosionRunBombs\": 1", StringComparison.Ordinal),
        ModifierCatalog.Default);

    // The short world's Endless with 6 s waves: a spinner from the start, wave 2 turning the board 3 s in (at 9 s, as the
    // spinner turns), and wave 3 bringing lava, whose card it reads.
    private static ArcadeCatalog TurningWaveEndless() => ArcadeCatalog.Parse(
        ArcadeTestHost.ShortWorldCatalog.Replace(
            "\"waveSeconds\": 60,",
            "\"waveSeconds\": 6, \"spawns\": [{ \"modifier\": \"spinner\", \"chance\": 1, \"maximum\": 1 }], \"waves\": [{ \"from\": 2, \"spawns\": [{ \"modifier\": \"spinner\", \"chance\": 1, \"maximum\": 1 }], \"weather\": [{ \"event\": \"board-turn\", \"at\": 3 }] }, { \"from\": 3, \"spawns\": [{ \"modifier\": \"lava\", \"chance\": 1, \"maximum\": 1 }] }],",
            StringComparison.Ordinal),
        ModifierCatalog.Default);

    // The short world's Endless with 9.75 s waves, each from wave 2 bringing a Thunderstorm 2 s in.
    private static ArcadeCatalog StormyWavesEndless() => ArcadeCatalog.Parse(
        ArcadeTestHost.ShortWorldCatalog.Replace(
            "\"waveSeconds\": 60,",
            "\"waveSeconds\": 9.75, \"waves\": [{ \"from\": 2, \"spawns\": [], \"weather\": [{ \"event\": \"thunderstorm\", \"at\": 2 }] }],",
            StringComparison.Ordinal),
        ModifierCatalog.Default);

    // The short world's Endless (a 60 s clock and 60 s waves), paying a coin a point, so any score pays.
    private static ArcadeCatalog CheapCoinsEndless() => ArcadeCatalog.Parse(
        ArcadeTestHost.ShortWorldCatalog.Replace("\"endlessPointsPerCoin\": 500", "\"endlessPointsPerCoin\": 1", StringComparison.Ordinal),
        ModifierCatalog.Default);

    private static void AssertTheRunEndedOnce(ArcadeTestHost host, ArcadeGameViewModel game, int coinsBefore)
    {
        ArcadeSession session = game.Session!;
        int coins = host.Catalog.Economy.CoinsForEndless(session.Score, session.CoinsEarned);
        (session.Wave, session.IsOver).Should().Be((2, true), "one Advance crossed into wave 2 and ran the clock out");
        game.Phase.Should().Be(ArcadePhase.EndlessOver, "the run ended");
        host.ProgressStore.Runs.Should().ContainSingle("it ended once");
        coins.Should().BePositive();
        host.Economy.Wallet.Coins.Should().Be(coinsBefore + coins, "its coins were paid, once");
    }

    // An Endless run whose tiles were all met; Settings, opened from the pause menu and closed again, drops the cards
    // seen, a reset clears them, and the next read of them is held open.
    private static async Task<(ArcadeTestHost Host, InMemoryIntroCards Cards, ArcadeGameViewModel Game)> EndlessReadingWaveCardsAsync()
    {
        var cards = new InMemoryIntroCards();
        var host = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed)) { IntroCards = cards };
        foreach (string id in ArcadeCatalog.Default.Endless.Spawns.Concat(ArcadeCatalog.Default.Endless.Waves.SelectMany(wave => wave.Spawns)).Select(spawn => spawn.ModifierId))
        {
            cards.Seen.Add(id);
        }

        ArcadeGameViewModel game = await host.GameAsync();
        game.PauseCommand.Execute(null);
        game.SettingsCommand.Execute(null);
        game.ResumeCommand.Execute(null);
        cards.Seen.Clear();
        cards.HoldReads();
        for (int i = 0; i < 4; i++)
        {
            host.TraceFreshWord(game);
        }

        return (host, cards, game);
    }

    // Plays half-second ticks until one waits: the tick that starts wave 2, reading its cards.
    private static async Task<Task> TickUntilTheCardsAreReadAsync(ArcadeTestHost host, ArcadeGameViewModel game)
    {
        for (int i = 0; i < 400; i++)
        {
            host.Clock.Advance(TimeSpan.FromMilliseconds(500));
            Task tick = game.OnClockTickAsync();
            if (!tick.IsCompleted)
            {
                return tick;
            }

            await tick;
        }

        throw new InvalidOperationException("No tick waited for the wave's cards.");
    }

    private static SettingsViewModel Settings(IIntroCardStore cards)
    {
        var audio = new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock };
        var repository = new Mock<ISettingsRepository>();
        repository.Setup(r => r.GetAsync(It.IsAny<string>())).ReturnsAsync((string?)null);
        return new SettingsViewModel(repository.Object, new Mock<INavigationService>().Object, audio.Object, new Mock<IThemeService>().Object, new Mock<IEffectsSettings>().Object, new Mock<IDisplaySettings>().Object, NullLogger<SettingsViewModel>.Instance, cards);
    }

    private static async Task WaitForAsync(Func<Task<bool>> condition)
    {
        for (int i = 0; i < 100 && !await condition(); i++)
        {
            await Task.Delay(20);
        }
    }

    // The cards seen in memory; its reads can be held open until the test releases them, as a slow database's are.
    private sealed class InMemoryIntroCards : IIntroCardStore
    {
        private TaskCompletionSource? _reads;

        public HashSet<string> Seen { get; } = new(StringComparer.Ordinal);

        public async Task<IReadOnlySet<string>> LoadSeenAsync()
        {
            if (_reads is { } gate)
            {
                await gate.Task.ConfigureAwait(true);
            }

            return new HashSet<string>(Seen, StringComparer.Ordinal);
        }

        public void HoldReads() => _reads = new TaskCompletionSource();

        public void ReleaseReads()
        {
            TaskCompletionSource gate = _reads ?? throw new InvalidOperationException("No read is held.");
            _reads = null;
            gate.SetResult();
        }

        public Task MarkSeenAsync(string cardId, DateTime seenAtUtc)
        {
            Seen.Add(cardId);
            return Task.CompletedTask;
        }

        public Task ResetAsync()
        {
            Seen.Clear();
            return Task.CompletedTask;
        }
    }
}
