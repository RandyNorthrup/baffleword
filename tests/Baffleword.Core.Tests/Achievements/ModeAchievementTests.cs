// <copyright file="ModeAchievementTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The seven M3 achievements, unlocked by the round events a completed round raises (ACHIEVEMENTS.md, Modes):
/// Take Your Time, Full Sweep, Unassisted, Architect, Long Haul, Purist and Fresh Perspective.
/// </summary>
public sealed class ModeAchievementTests
{
    private static readonly GameStatistics _stats = new() { TotalRoundsPlayed = 3, RankedRoundsPlayed = 1 };

    [Fact]
    public void TakeYourTime_UnlocksWhenAnUntimedCasualBoardIsFinished()
    {
        GameRound round = Casual("CAT");

        Unlocked(round).Should().Contain("casual.take-your-time");
    }

    [Fact]
    public void TakeYourTime_NeedsAFoundWord_SoPressingFinishAtOnceIsNotEnough()
    {
        Unlocked(Casual()).Should().NotContain(["casual.take-your-time", "casual.unassisted"]);
    }

    [Fact]
    public void TakeYourTime_IsForCasual_NotAnUntimedCustomRound()
    {
        GameRound custom = Round(GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: true), "CAT");

        Unlocked(custom).Should().NotContain("casual.take-your-time");
    }

    [Fact]
    public void FullSweep_UnlocksWhenEveryWordOnACasualBoardIsFound()
    {
        GameRound round = Casual("CAT", "DOG", "BIRD");
        round.AllPossibleWords = ["CAT", "DOG", "BIRD"];

        Unlocked(round).Should().Contain("casual.full-sweep");
    }

    [Fact]
    public void FullSweep_DoesNotUnlockWithOneWordMissing()
    {
        GameRound round = Casual("CAT", "DOG");
        round.AllPossibleWords = ["CAT", "DOG", "BIRD"];

        Unlocked(round).Should().NotContain("casual.full-sweep");
    }

    [Fact]
    public void Unassisted_UnlocksForACasualBoardFinishedWithoutHints()
    {
        Unlocked(Casual("CAT")).Should().Contain("casual.unassisted");
    }

    [Fact]
    public void Unassisted_DoesNotUnlockAfterAHint()
    {
        GameRound round = Casual("CAT");
        round.RecordHint();

        Unlocked(round).Should().NotContain("casual.unassisted");
        Unlocked(round).Should().Contain("casual.take-your-time", "a hinted board is still finished");
    }

    [Theory]
    [InlineData(GameMode.Standard, 1, 3)]
    [InlineData(GameMode.BigBoard, 0, 5)]
    [InlineData(GameMode.SuperBoard, 7, 4)]
    public void Architect_UnlocksForAnyCustomGame(GameMode board, int timerMinutes, int minimumWordLength)
    {
        GameSetup setup = GameSetup.Custom(board, timerMinutes == 0 ? null : TimeSpan.FromMinutes(timerMinutes), minimumWordLength, hintsEnabled: false);

        Unlocked(Round(setup)).Should().Contain("custom.architect");
    }

    [Fact]
    public void Architect_IsNotForCasualOrTournament()
    {
        Unlocked(Casual("CAT")).Should().NotContain("custom.architect");
        Unlocked(Round(GameSetup.Tournament(GameMode.Standard), "CAT")).Should().NotContain("custom.architect");
    }

    [Fact]
    public void LongHaul_UnlocksWhenATenMinuteCustomTimerRunsOut()
    {
        var clock = new ManualTimeProvider();
        GameRound round = Round(GameSetup.Custom(GameMode.BigBoard, TimeSpan.FromMinutes(10), 4, hintsEnabled: true), clock);
        clock.Advance(TimeSpan.FromMinutes(10));
        round.State = GameRoundState.Ended;

        Unlocked(round).Should().Contain("custom.long-haul");
    }

    [Fact]
    public void LongHaul_DoesNotUnlockForANineMinuteTimer_OrBeforeTheTimeIsUp()
    {
        var clock = new ManualTimeProvider();
        GameRound nine = Round(GameSetup.Custom(GameMode.BigBoard, TimeSpan.FromMinutes(9), 4, hintsEnabled: true), clock);
        GameRound early = Round(GameSetup.Custom(GameMode.BigBoard, TimeSpan.FromMinutes(10), 4, hintsEnabled: true), clock);
        clock.Advance(TimeSpan.FromMinutes(9.5));

        Unlocked(nine).Should().NotContain("custom.long-haul");
        Unlocked(early).Should().NotContain("custom.long-haul", "the ten minutes have not all been played");
    }

    [Fact]
    public void Purist_UnlocksForAFinishedSixBySixCustomRoundWithMinimumLengthFive()
    {
        Unlocked(Round(GameSetup.Custom(GameMode.SuperBoard, null, 5, hintsEnabled: false), "QUIETER")).Should().Contain("custom.purist");
    }

    [Theory]
    [InlineData(GameMode.BigBoard, 5)]
    [InlineData(GameMode.SuperBoard, 4)]
    public void Purist_NeedsBothTheSixBySixBoardAndMinimumLengthFive(GameMode board, int minimumWordLength)
    {
        Unlocked(Round(GameSetup.Custom(board, null, minimumWordLength, hintsEnabled: false), "QUIETER")).Should().NotContain("custom.purist");
    }

    [Theory]
    [InlineData(PlayStyle.Tournament)]
    [InlineData(PlayStyle.Casual)]
    [InlineData(PlayStyle.Custom)]
    public void FreshPerspective_UnlocksAfterTenRotationsInOneRound_InEveryStyle(PlayStyle style)
    {
        GameRound round = Round(Setup(style), "CAT");

        // ACHIEVEMENTS.md: "Rotate the board 10 times in one round".
        for (int i = 0; i < 10; i++)
        {
            round.RecordRotation();
        }

        Unlocked(round).Should().Contain("board.fresh-perspective");
    }

    [Fact]
    public void FreshPerspective_DoesNotUnlockAfterNineRotations()
    {
        GameRound round = Round(GameSetup.Tournament(GameMode.Standard), "CAT");
        for (int i = 0; i < 9; i++)
        {
            round.RecordRotation();
        }

        Unlocked(round).Should().NotContain("board.fresh-perspective");
    }

    [Fact]
    public async Task RoundEvents_AddToTheirCountersInTheStore()
    {
        var store = new FakeAchievementStore();
        AchievementService sut = AchievementTestData.Service(store);
        GameRound round = Casual("CAT");

        sut.CheckAchievements(round, _stats);
        await sut.FlushAsync();

        sut.GetCounterValue(RoundEvents.UntimedBoardsFinished).Should().Be(1);
        sut.GetCounterValue(RoundEvents.HintFreeBoardsFinished).Should().Be(1);
        sut.GetCounterValue(RoundEvents.FullSweeps).Should().Be(0);
        store.Counter(RoundEvents.UntimedBoardsFinished).Should().Be(1, "the counter is persisted");
    }

    [Fact]
    public void RoundEvents_ListsEveryCounterOnce_AndEachIsAShippedTotalCounterInTheCatalog()
    {
        RoundEvents.AllCounters.Should().OnlyHaveUniqueItems().And.HaveCount(15);
        foreach (string counter in RoundEvents.AllCounters)
        {
            AchievementCounterDefinition definition = AchievementCatalog.Default.FindCounter(counter)!;
            definition.Kind.Should().Be(CounterKind.Total);
            FeatureAvailability.Shipped.IsAvailable(definition.Feature).Should().BeTrue($"{counter} belongs to a shipped feature");
        }
    }

    private static GameSetup Setup(PlayStyle style) => style switch
    {
        PlayStyle.Casual => GameSetup.Casual(GameMode.Standard),
        PlayStyle.Custom => GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: false),
        _ => GameSetup.Tournament(GameMode.Standard),
    };

    private static GameRound Casual(params string[] words) => Round(GameSetup.Casual(GameMode.Standard), words);

    private static GameRound Round(GameSetup setup, params string[] words)
    {
        GameRound round = AchievementTestData.Round(setup, words);
        round.AllPossibleWords ??= [.. words, "ZZZ"];
        round.TotalPossibleWords = round.AllPossibleWords.Count;
        return round;
    }

    private static GameRound Round(GameSetup setup, TimeProvider clock) =>
        new(AchievementTestData.Board(setup.Board == GameMode.BigBoard ? 5 : 4), setup, clock) { AllPossibleWords = ["ZZZZ"], TotalPossibleWords = 1 };

    private static List<string> Unlocked(GameRound round) =>
        [.. AchievementTestData.Service().CheckAchievements(round, _stats).Select(a => a.Key)];
}
