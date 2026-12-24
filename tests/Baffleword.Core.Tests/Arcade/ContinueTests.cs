// <copyright file="ContinueTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Results;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// In Core: a Level Run's failed level can be continued once a run, the Extra Life's time going back on the clock
/// and play resuming on the same board with the score kept (a boss fight's HP and phase too); a second failure, or a
/// session that ended another way, can't. The Extra Life is a bank item the shop sells beside its stock, never used in
/// play; a boss's first defeat pays 100 coins and an Extra Life. The boss's trophy
/// moment and its counter events.
/// </summary>
public sealed class ContinueTests
{
    private static readonly BoardSeed _runSeed = new(0xB055_B055UL);
    private static readonly ArcadeWorld _meadow = ArcadeCatalog.Default.GetWorld("meadow");

    [Fact]
    public void AFailedLevel_ContinuesOnce_WithTheExtraLifesTime_OnTheSameBoard_WithTheScoreKept()
    {
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed);
        ArcadeSession session = Start(run);
        session.Advance(TimeSpan.FromHours(1));
        int[] board = Ids(session);
        int score = session.Score;
        run.CompleteLevel(session);
        TimeSpan extra = ArcadeCatalog.Default.Economy.ExtraLife!.Duration;

        bool offered = run.CanContinue;
        run.Continue(session, extra);

        (offered, run.Outcome, run.HasContinued, run.Results.Count).Should().Be((true, null, true, 0), "the failure is taken back");
        (session.IsOver, session.Timer.Remaining, session.Score, session.Continued).Should().Be((false, extra, score, true));
        Ids(session).Should().Equal(board, "the same board");
        extra.Should().Be(TimeSpan.FromSeconds(30));

        session.Advance(TimeSpan.FromHours(1));
        ArcadeLevelResult again = run.CompleteLevel(session);

        (again.Continued, run.Outcome, run.CanContinue).Should().Be((true, ArcadeRunOutcome.Failed, false), "one Continue a run");
        FluentActions.Invoking(() => run.Continue(session, extra)).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ABossLevel_Continues_WithTheBossesHpAndPhaseKept()
    {
        BossArena arena = BossArena.Start(BossFightTests.MoleKing);
        arena.SubmitAWord(3);
        int hp = arena.Fight.Hp;
        arena.Session.Advance(TimeSpan.FromHours(1));

        arena.Session.Revive(TimeSpan.FromSeconds(30));

        (arena.Session.IsOver, arena.Fight.Hp, arena.Fight.IsDefeated).Should().Be((false, hp, false));
    }

    [Fact]
    public void ASessionThatEndedAnotherWay_OrStillRuns_CantBeRevived()
    {
        BossArena beaten = BossArena.Start(BossFightTests.MoleKing with { Hp = 1 });
        beaten.SubmitAWord(3);
        BossArena running = BossArena.Start(BossFightTests.MoleKing);

        FluentActions.Invoking(() => beaten.Session.Revive(TimeSpan.FromSeconds(30))).Should().Throw<InvalidOperationException>("the boss was beaten");
        FluentActions.Invoking(() => running.Session.Revive(TimeSpan.FromSeconds(30))).Should().Throw<InvalidOperationException>("its clock still runs");
    }

    [Fact]
    public void TheExtraLife_IsABankItem_TheShopSellsBesideItsStock_NeverUsedInPlay()
    {
        ArcadeEconomy economy = ArcadeCatalog.Default.Economy;
        ConsumableDefinition life = economy.ExtraLife!;
        BossArena arena = BossArena.Start(BossFightTests.MoleKing);

        (life.Id, life.Kind, life.Price).Should().Be(("extra-life", ConsumableKind.ExtraLife, 150));
        economy.Consumables.Should().NotContain(consumable => consumable.Kind == ConsumableKind.ExtraLife, "it never fills a loadout slot");
        economy.Get("extra-life").Should().BeSameAs(life);
        ArcadeShop.ExtraLifeOffer(economy).Should().Be(new ShopOffer(life, 150, IsDeal: false));
        ArcadeShop.StockFor(_runSeed, 1, economy).Should().NotContain(offer => offer.Consumable.Kind == ConsumableKind.ExtraLife, "the stock is drawn as before");
        ConsumableEffects.Apply(arena.Session, life).Status.Should().Be(ConsumableUseStatus.NotInPlay);
        arena.Session.ConsumablesUsed.Should().Be(0);
    }

    [Fact]
    public void ABossesFirstDefeat_PaysItsLoot_AndTheCatalogRefusesLootWithoutAnExtraLife()
    {
        ArcadeEconomy economy = ArcadeCatalog.Default.Economy;
        var beaten = new ArcadeLevelResult { WorldId = "meadow", Level = 11, Score = 5000, Stars = 2, BossDefeated = true };

        int again = economy.CoinsForLevel(beaten);
        int first = economy.CoinsForLevel(beaten with { FirstBossDefeat = true });

        (economy.BossLootCoins, economy.BossLootExtraLives).Should().Be((100, 1));
        (first - again).Should().Be(100, "the first defeat pays 100 coins more");
        Action load = () => ArcadeCatalog.Parse(
            ArcadeCatalogTests.Catalog(ArcadeCatalogTests.ValidWorld, ArcadeCatalogTests.ValidEndless, economy: ArcadeCatalogTests.ValidEconomy.Replace("\"consumables\":", "\"bossLoot\": { \"coins\": 100, \"extraLives\": 1 }, \"consumables\":", StringComparison.Ordinal)),
            ModifierCatalog.Default);
        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain("Extra Lives only when the catalog has one");
    }

    [Fact]
    public void ABossBeaten_IsItsOwnTrophyMoment_AndCountsForItsWorld_PureAndWithThreeLetterWords()
    {
        var beaten = new ArcadeLevelResult { WorldId = "glacier", Level = 11, Score = 9000, Stars = 3, BossDefeated = true, WordsFound = 30, LongestWord = "ICE" };

        IReadOnlyList<ArcadeCounterEvent> pure = ArcadeEvents.ForLevel(beaten, 22);
        IReadOnlyList<ArcadeCounterEvent> helped = ArcadeEvents.ForLevel(beaten with { ConsumablesUsed = 1, LongestWord = "FROST", Continued = true }, 22);

        TrophyMoment.BossDefeated("Ice Dragon").Should().Be(new TrophyMoment(TrophyMomentKind.BossDefeated, "Ice Dragon Defeated!"));
        pure.Should().Contain([
            new ArcadeCounterEvent("glacier.boss-defeats", CounterKind.Total, 1),
            new ArcadeCounterEvent("glacier.boss-pure-defeats", CounterKind.Total, 1),
            new ArcadeCounterEvent(ArcadeEvents.ThreeLetterBossWins, CounterKind.Total, 1)
        ]);
        helped.Should().Contain([new ArcadeCounterEvent("glacier.boss-defeats", CounterKind.Total, 1), new ArcadeCounterEvent(ArcadeEvents.ContinueClears, CounterKind.Total, 1)]);
        helped.Should().NotContain(e => e.CounterId == "glacier.boss-pure-defeats" || e.CounterId == ArcadeEvents.ThreeLetterBossWins, "a consumable was used, and a five-letter word");
        ArcadeEvents.ForLevel(beaten with { BossDefeated = false }, 22).Should().NotContain(e => e.CounterId.Contains("boss", StringComparison.Ordinal));
    }

    private static ArcadeSession Start(ArcadeRun run)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(["ZZZ"]);
        return new ArcadeSession(ArcadeSessionRules.ForLevel(run.Level) with { MinimumWords = 0 }, run.LevelSeed, dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));
    }

    private static int[] Ids(ArcadeSession session) => [.. session.Board.Positions.Select(square => session.Board.TileAt(square).Id)];
}
