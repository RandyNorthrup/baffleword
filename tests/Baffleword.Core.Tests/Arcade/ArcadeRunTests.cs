// <copyright file="ArcadeRunTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// A Level Run plays a world's levels in order, each on a seed derived from the run's; a level ended below
/// its target ends the run, a cleared level earns its stars and moves on, and clearing the last level clears the world.
/// A finished run, and a finished Endless run, are recorded with what their achievements are judged on. The derived
/// seeds are golden values from an independent Python port.
/// </summary>
public sealed class ArcadeRunTests
{
    private static readonly BoardSeed _runSeed = new(0x0A4D_6E5F_3B2C_1907);
    private static readonly ArcadeWorld _meadow = ArcadeCatalog.Default.GetWorld("meadow");

    [Fact]
    public void LevelSeeds_AreDrawnFromTheRunSeed_OnTheirOwnStream()
    {
        ArcadeSeeds.LevelSeed(_runSeed, 1).Value.Should().Be(0xD113_53C8_1960_87CAUL);
        ArcadeSeeds.LevelSeed(_runSeed, 2).Value.Should().Be(0x619A_FD62_6961_92C0UL);
        ArcadeSeeds.LevelSeed(_runSeed, 3).Value.Should().Be(0x90B7_23AE_1CE0_2340UL);
        ArcadeSeeds.LevelSeed(_runSeed, 10).Value.Should().Be(0x855F_E647_8D27_2F0AUL);
        FluentActions.Invoking(() => ArcadeSeeds.LevelSeed(_runSeed, 0)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ARun_StartsAtLevelOne_OnTheLevelsSeedAndRules()
    {
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed);

        run.LevelNumber.Should().Be(1);
        run.Level.Should().BeSameAs(_meadow.Levels[0]);
        run.LevelSeed.Should().Be(ArcadeSeeds.LevelSeed(_runSeed, 1));
        run.IsOver.Should().BeFalse();

        ArcadeSession session = run.StartLevel(new TrieDictionaryProvider(), Solver());
        session.Seed.Should().Be(run.LevelSeed);
        session.Rules.Should().Be(ArcadeSessionRules.ForLevel(_meadow.Levels[0]));
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(100));
    }

    [Fact]
    public void AWorldWithoutLevels_CantStartARun()
    {
        FluentActions.Invoking(() => ArcadeRun.Start(ArcadeCatalog.Default.GetWorld("sands") with { Levels = [] }, _runSeed))
            .Should().Throw<ArgumentException>().WithMessage("*'sands' has no levels*");
    }

    [Fact]
    public void ALevelEndedAtItsTarget_EarnsItsStars_AndTheRunMovesOn()
    {
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed);

        ArcadeLevelResult result = run.CompleteLevel(Finished(run, score: _meadow.Levels[0].Target));

        result.Should().Match<ArcadeLevelResult>(r => r.WorldId == "meadow" && r.Level == 1 && r.Stars == 1 && r.Cleared);
        run.LevelNumber.Should().Be(2);
        run.IsOver.Should().BeFalse();
        run.LevelSeed.Should().Be(ArcadeSeeds.LevelSeed(_runSeed, 2));
    }

    [Fact]
    public void ALevelEndedOnePointShort_EndsTheRun()
    {
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed);

        ArcadeLevelResult result = run.CompleteLevel(Finished(run, score: _meadow.Levels[0].Target - 1));

        result.Stars.Should().Be(0);
        run.Outcome.Should().Be(ArcadeRunOutcome.Failed);
        run.LevelNumber.Should().Be(1, "the run ended on the level it failed");
        FluentActions.Invoking(() => run.StartLevel(new TrieDictionaryProvider(), Solver())).Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(999, 0)]
    [InlineData(1000, 1)]
    [InlineData(1799, 1)]
    [InlineData(1800, 2)]
    [InlineData(2600, 3)]
    [InlineData(99_999, 3)]
    public void Stars_FollowTheLevelsThresholds(int score, int stars) =>
        _meadow.Levels[0].StarsFor(score).Should().Be(stars);

    // The world's last level is its boss level; a Level Run that beats the boss clears the world, with stars by
    // the time left. The boss here falls to one word.
    [Fact]
    public void ClearingTheTenLevels_ThenBeatingTheBoss_ClearsTheWorld()
    {
        ArcadeWorld meadow = WithBossHp(_meadow, 1);
        ArcadeRun run = ArcadeRun.Start(meadow, _runSeed);

        for (int level = 1; level < meadow.Levels.Count; level++)
        {
            run.CompleteLevel(Finished(run, score: run.Level.StarScores[2]));
        }

        run.Level.Boss.Should().NotBeNull("control: the eleventh level is the boss level");
        BossArena arena = BossArena.Start(ArcadeSessionRules.ForLevel(run.Level) with { MinimumWords = 0 }, run.LevelSeed);
        arena.SubmitAWord(3).Boss!.Defeated.Should().BeTrue();
        ArcadeLevelResult beaten = run.CompleteLevel(arena.Session);

        run.Outcome.Should().Be(ArcadeRunOutcome.WorldCleared);
        run.LevelsCleared.Should().Be(11);
        beaten.Stars.Should().Be(3, "the boss fell with more than half the timer left");
        run.Results.Should().AllSatisfy(result => result.Stars.Should().Be(3));
    }

    // When the clock runs out before the boss is beaten, the boss level fails, whatever the score.
    [Fact]
    public void ABossLevel_ThatRunsOutOfTime_Fails()
    {
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed);
        for (int level = 1; level < _meadow.Levels.Count; level++)
        {
            run.CompleteLevel(Finished(run, score: run.Level.StarScores[2]));
        }

        ArcadeLevelResult result = run.CompleteLevel(Finished(run, score: 100_000));

        (result.Stars, result.Cleared, run.Outcome).Should().Be((0, false, ArcadeRunOutcome.Failed));
    }

    [Fact]
    public void ALevel_IsCompleteOnlyOnceItsSessionIsOver_AndQuittingEndsTheRun()
    {
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed);
        ArcadeSession playing = run.StartLevel(new TrieDictionaryProvider(), Solver());

        FluentActions.Invoking(() => run.CompleteLevel(playing)).Should().Throw<InvalidOperationException>();
        run.Quit();

        run.Outcome.Should().Be(ArcadeRunOutcome.Quit);
        run.Quit();
        run.Outcome.Should().Be(ArcadeRunOutcome.Quit);
    }

    [Fact]
    public void AFinishedLevel_RecordsItsWordsComboAndPlayTime()
    {
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed);
        var dictionary = new TrieDictionaryProvider();
        ArcadeSession session = run.StartLevel(dictionary, Solver(dictionary));
        ArcadeSessionTests.SubmitFreshWord(session, dictionary);
        ArcadeSessionTests.SubmitFreshWord(session, dictionary);
        session.Advance(TimeSpan.FromSeconds(100));

        ArcadeLevelResult result = run.CompleteLevel(session);

        result.WordsFound.Should().Be(2);
        result.Score.Should().Be(session.Score);
        result.BestComboHundredths.Should().Be(150);
        result.PlayTime.Should().Be(TimeSpan.FromSeconds(100));
        result.LongestWord.Should().Be(session.LongestWord).And.NotBeEmpty();
        result.LettersUsed.Should().Be(session.LettersUsed).And.NotBeEmpty();
        result.Fevers.Should().Be(session.Fever.Count);
    }

    [Fact]
    public void AFinishedRun_IsRecordedAsItsLevelsAddedUp()
    {
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed);
        DateTime started = new(2026, 10, 23, 9, 0, 0, DateTimeKind.Utc);
        FluentActions.Invoking(() => run.ToRecord(started, started)).Should().Throw<InvalidOperationException>("the run goes on");
        var dictionary = new TrieDictionaryProvider();
        ArcadeSession first = run.StartLevel(dictionary, Solver(dictionary));
        ArcadeSessionTests.SubmitFreshWord(first, dictionary);
        first.Advance(TimeSpan.FromHours(1));

        ArcadeLevelResult played = run.CompleteLevel(first);
        ArcadeRunRecord record = run.ToRecord(started, started.AddMinutes(4));

        played.Cleared.Should().BeFalse("one three-letter word misses the 1,000 target");
        played.PlayTime.Should().Be(TimeSpan.FromSeconds(100), "the clock stops counting when it runs out");
        record.Should().BeEquivalentTo(new ArcadeRunRecord
        {
            Mode = ArcadeMode.LevelRun,
            WorldId = "meadow",
            Seed = _runSeed,
            Outcome = ArcadeRunOutcome.Failed,
            Score = played.Score,
            LevelsCleared = 0,
            LastLevel = 1,
            WordsFound = 1,
            LongestWord = played.LongestWord,
            BestComboHundredths = 125,
            Fevers = 0,
            LettersUsed = played.LettersUsed,
            PlayTime = TimeSpan.FromSeconds(100),
            StartedAtUtc = started,
            FinishedAtUtc = started.AddMinutes(4),
        });
    }

    [Fact]
    public void ARunOfSeveralLevels_AddsUpItsScoresWordsFeversAndLetters()
    {
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed);
        run.CompleteLevel(Finished(run, score: run.Level.StarScores[2]));
        run.CompleteLevel(Finished(run, score: run.Level.StarScores[0]));
        run.Quit();

        ArcadeRunRecord record = run.ToRecord(DateTime.UnixEpoch, DateTime.UnixEpoch);

        record.Outcome.Should().Be(ArcadeRunOutcome.Quit);
        record.Score.Should().Be(_meadow.Levels[0].StarScores[2] + _meadow.Levels[1].StarScores[0]);
        record.LevelsCleared.Should().Be(2);
        record.LastLevel.Should().Be(3, "the run was quit at level 3, before it was played");
        record.PlayTime.Should().Be(run.Results[0].PlayTime + run.Results[1].PlayTime);
        record.LettersUsed.Should().BeEmpty("the scores came from a bonus, not from words");
        record.BestComboHundredths.Should().Be(ArcadeLevelResult.NoCombo);
    }

    [Fact]
    public void AFinishedEndlessRun_IsRecordedFromItsSession()
    {
        var dictionary = new TrieDictionaryProvider();
        ArcadeSessionRules rules = ArcadeSessionRules.ForEndless(ArcadeCatalog.Default.Endless) with { Spawns = [], MinimumWords = 0 };
        var timeUp = new ArcadeSession(rules, _runSeed, dictionary, Solver(dictionary));
        ArcadeSessionTests.SubmitFreshWord(timeUp, dictionary);
        timeUp.Advance(TimeSpan.FromHours(1));
        var quit = new ArcadeSession(rules, _runSeed, dictionary, Solver(dictionary));
        quit.End();

        ArcadeRunRecord record = ArcadeRunRecord.ForEndless(timeUp, DateTime.UnixEpoch, DateTime.UnixEpoch.AddMinutes(2));

        record.Should().Match<ArcadeRunRecord>(r => r.Mode == ArcadeMode.Endless && r.WorldId == null && r.Seed == _runSeed
            && r.Outcome == ArcadeRunOutcome.TimeUp && r.Score == timeUp.Score && r.WordsFound == 1 && r.LettersUsed == timeUp.LettersUsed
            && r.PlayTime == timeUp.Timer.Elapsed && r.LevelsCleared == 0 && r.LastLevel == 0);
        ArcadeRunRecord.ForEndless(quit, DateTime.UnixEpoch, DateTime.UnixEpoch).Outcome.Should().Be(ArcadeRunOutcome.Quit);
        FluentActions.Invoking(() => ArcadeRunRecord.ForEndless(new ArcadeSession(rules, _runSeed, dictionary, Solver(dictionary)), DateTime.UnixEpoch, DateTime.UnixEpoch))
            .Should().Throw<ArgumentException>("an Endless run still being played has no record yet");
        FluentActions.Invoking(() => ArcadeRunRecord.ForEndless(Finished(ArcadeRun.Start(_meadow, _runSeed), 1), DateTime.UnixEpoch, DateTime.UnixEpoch))
            .Should().Throw<ArgumentException>("a level is not an Endless run");
    }

    [Fact]
    public void ARunsLevels_PlayByTheRunsTuning()
    {
        ArcadeTuning tuning = ArcadeTuning.Shipped with { PointsPerTournamentPoint = 7 };
        ArcadeRun run = ArcadeRun.Start(_meadow, _runSeed, tuning);

        run.StartLevel(new TrieDictionaryProvider(), Solver()).Rules.Tuning.Should().BeSameAs(tuning);
        ArcadeRun.Start(_meadow, _runSeed).Tuning.Should().BeSameAs(ArcadeCatalog.Default.Tuning);
    }

    private static BoardSolver Solver(IDictionaryProvider? dictionary = null) =>
        new(dictionary ?? new TrieDictionaryProvider(), NullLogger<BoardSolver>.Instance);

    // The current level's session, ended with a score: the score comes from a modifier bonus, then the time runs out.
    private static ArcadeWorld WithBossHp(ArcadeWorld world, int hp) => world with
    {
        Levels = [.. world.Levels.Take(world.Levels.Count - 1), world.Levels[^1] with { Boss = world.Levels[^1].Boss! with { Hp = hp } }],
    };

    private static ArcadeSession Finished(ArcadeRun run, int score)
    {
        var dictionary = new TrieDictionaryProvider();
        ArcadeSession session = new(
            ArcadeSessionRules.ForLevel(run.Level) with { Spawns = [new("test-points", 1.0, 1)], MinimumWords = 0 },
            run.LevelSeed,
            dictionary,
            Solver(dictionary),
            new ModifierCatalog([.. ModifierCatalog.Default.All, new PointsModifier(score)]));
        session.Advance(TimeSpan.FromSeconds(1));
        session.Advance(TimeSpan.FromHours(1));
        return session;
    }

    // Gives its score once, on the first tick.
    private sealed class PointsModifier(int points) : TileModifier("test-points", ModifierKind.Bonus)
    {
        public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed) =>
            context.Tile.ModifierState.Charges == 0 && points > 0
                ? [new ScoreBonusEffect(points), new SetModifierStateEffect(context.Position, context.Tile.ModifierState with { Charges = 1 })]
                : [];
    }
}
