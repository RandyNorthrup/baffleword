// <copyright file="GameRoundTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Models;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// Tests for the <see cref="GameRound"/> class.
/// </summary>
public sealed class GameRoundTests
{
    [Fact]
    public void Constructor_InitializesCorrectly()
    {
        GameBoard board = CreateTestBoard();
        var round = new GameRound(board, TimeSpan.FromMinutes(3), 3);

        round.Board.Should().BeSameAs(board);
        round.TimerDuration.Should().Be(TimeSpan.FromMinutes(3));
        round.MinimumWordLength.Should().Be(3);
        round.State.Should().Be(GameRoundState.Playing);
        round.Score.Should().Be(0);
        round.ValidWordCount.Should().Be(0);
    }

    [Fact]
    public void Constructor_WithMinWordLengthBelow3_ThrowsArgumentOutOfRangeException()
    {
        GameBoard board = CreateTestBoard();

        Action act = () => new GameRound(board, TimeSpan.FromMinutes(3), 2);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AddWordResult_ValidWord_IncrementsScore()
    {
        GameBoard board = CreateTestBoard();
        var round = new GameRound(board, TimeSpan.FromMinutes(3), 3);

        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1));

        round.Score.Should().Be(1);
        round.ValidWordCount.Should().Be(1);
    }

    [Fact]
    public void AddWordResult_InvalidWord_DoesNotIncrementScore()
    {
        GameBoard board = CreateTestBoard();
        var round = new GameRound(board, TimeSpan.FromMinutes(3), 3);

        round.AddWordResult(new WordResult("XYZ", WordStatus.NotInDictionary, 0));

        round.Score.Should().Be(0);
        round.InvalidSubmissionCount.Should().Be(1);
    }

    [Fact]
    public void HasBeenSubmitted_ReturnsTrueForPreviouslySubmittedValidWord()
    {
        GameBoard board = CreateTestBoard();
        var round = new GameRound(board, TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1));

        round.HasBeenSubmitted("CAT").Should().BeTrue();
        round.HasBeenSubmitted("cat").Should().BeTrue();
    }

    [Fact]
    public void HasBeenSubmitted_ReturnsFalseForUnsubmittedWord()
    {
        GameBoard board = CreateTestBoard();
        var round = new GameRound(board, TimeSpan.FromMinutes(3), 3);

        round.HasBeenSubmitted("DOG").Should().BeFalse();
    }

    [Fact]
    public void CompletionPercentage_CalculatesCorrectly()
    {
        GameBoard board = CreateTestBoard();
        var round = new GameRound(board, TimeSpan.FromMinutes(3), 3);
        round.TotalPossibleWords = 100;
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1));
        round.AddWordResult(new WordResult("DOG", WordStatus.Valid, 1));

        round.CompletionPercentage.Should().BeApproximately(2.0, 0.001);
    }

    [Fact]
    public void Constructor_StartedAt_ComesFromTimeProvider()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 3, 14, 9, 26, 53, TimeSpan.Zero));

        var round = new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(3), 3, GameMode.Standard, clock);

        round.StartedAt.Should().Be(new DateTime(2026, 3, 14, 9, 26, 53, DateTimeKind.Utc));
    }

    [Fact]
    public void ElapsedPlayTime_ExcludesPausedTime()
    {
        // Play 30 s, pause 100 s, resume, play 10 s => 40 s of active play.
        var clock = new ManualTimeProvider();
        var round = new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(3), 3, GameMode.Standard, clock);

        clock.Advance(TimeSpan.FromSeconds(30));
        round.State = GameRoundState.Paused;
        clock.Advance(TimeSpan.FromSeconds(100));
        round.State = GameRoundState.Playing;
        clock.Advance(TimeSpan.FromSeconds(10));

        round.ElapsedPlayTime.Should().Be(TimeSpan.FromSeconds(40));
        round.TimeRemaining.Should().Be(TimeSpan.FromSeconds(140));
    }

    [Fact]
    public void ElapsedPlayTime_IsCappedAtTimerDuration_AndTimeRemainingNeverNegative()
    {
        var clock = new ManualTimeProvider();
        var round = new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(2), 3, GameMode.Standard, clock);

        clock.Advance(TimeSpan.FromSeconds(125));

        round.ElapsedPlayTime.Should().Be(TimeSpan.FromMinutes(2));
        round.TimeRemaining.Should().Be(TimeSpan.Zero);
        round.IsOutOfTime.Should().BeTrue();
    }

    [Fact]
    public void ElapsedPlayTime_StopsAdvancingAfterRoundEnds()
    {
        var clock = new ManualTimeProvider();
        var round = new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(3), 3, GameMode.Standard, clock);

        clock.Advance(TimeSpan.FromSeconds(25));
        round.State = GameRoundState.Ended;
        clock.Advance(TimeSpan.FromSeconds(60));

        round.ElapsedPlayTime.Should().Be(TimeSpan.FromSeconds(25));
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void Constructor_WithSetup_ExposesTheSetupAndItsRules(GameMode board)
    {
        GameSetup setup = GameSetup.Tournament(board);

        var round = new GameRound(CreateTestBoard(), setup, new ManualTimeProvider());

        round.Setup.Should().BeSameAs(setup);
        round.Mode.Should().Be(board);
        round.TimerDuration.Should().Be(setup.TimerDuration!.Value);
        round.MinimumWordLength.Should().Be(setup.MinimumWordLength);
        round.TimeRemaining.Should().Be(setup.TimerDuration.Value);
    }

    [Fact]
    public void UntimedRound_NeverRunsOutOfTime_AndCountsAllItsPlayTime()
    {
        // M3: Casual (and Custom with no timer) rounds have no timer; they run until the player finishes them.
        var clock = new ManualTimeProvider();
        var round = new GameRound(CreateTestBoard(), GameSetup.Casual(GameMode.Standard), clock);

        clock.Advance(TimeSpan.FromHours(3));

        round.IsTimed.Should().BeFalse();
        round.TimerDuration.Should().BeNull();
        round.TimeRemaining.Should().BeNull("an untimed round has no time left to count down");
        round.IsOutOfTime.Should().BeFalse();
        round.State.Should().Be(GameRoundState.Playing);
        round.ElapsedPlayTime.Should().Be(TimeSpan.FromHours(3), "nothing caps an untimed round's play time");
    }

    [Fact]
    public void UntimedRound_PauseStillStopsThePlayClock()
    {
        var clock = new ManualTimeProvider();
        var round = new GameRound(CreateTestBoard(), GameSetup.Custom(GameMode.Standard, null, 4, hintsEnabled: false), clock);

        clock.Advance(TimeSpan.FromSeconds(30));
        round.State = GameRoundState.Paused;
        clock.Advance(TimeSpan.FromMinutes(20));
        round.State = GameRoundState.Playing;
        clock.Advance(TimeSpan.FromSeconds(12));

        round.ElapsedPlayTime.Should().Be(TimeSpan.FromSeconds(42));
        round.IsOutOfTime.Should().BeFalse();
    }

    [Fact]
    public void RecordHint_CountsHints_OnlyWhenTheSetupAllowsThem_AndOnlyWhilePlaying()
    {
        var casual = new GameRound(CreateTestBoard(), GameSetup.Casual(GameMode.Standard));
        var tournament = new GameRound(CreateTestBoard(), GameSetup.Tournament(GameMode.Standard));

        casual.RecordHint();
        casual.RecordHint();
        Action tournamentHint = tournament.RecordHint;
        casual.State = GameRoundState.Paused;
        Action pausedHint = casual.RecordHint;

        casual.HintsUsed.Should().Be(2);
        tournamentHint.Should().Throw<InvalidOperationException>().WithMessage("*not allowed*Tournament*");
        tournament.HintsUsed.Should().Be(0);
        pausedHint.Should().Throw<InvalidOperationException>();
        casual.HintsUsed.Should().Be(2);
    }

    [Fact]
    public void RecordRotation_CountsTurns_InEveryStyle_WhilePlaying()
    {
        var tournament = new GameRound(CreateTestBoard(), GameSetup.Tournament(GameMode.Standard));

        for (int i = 0; i < 10; i++)
        {
            tournament.RecordRotation();
        }

        tournament.Rotations.Should().Be(10, "rotating a physical tray is allowed in Tournament too");
        tournament.State = GameRoundState.Ended;
        ((Action)tournament.RecordRotation).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void RemainingWordsByLength_CountsTheBoardsWordsLeftPerLength()
    {
        var round = new GameRound(CreateTestBoard(), GameSetup.Casual(GameMode.Standard))
        {
            AllPossibleWords = ["CAT", "DOG", "EGG", "SALT", "TONE", "STONE"],
        };
        round.AddWordResult(new WordResult("DOG", WordStatus.Valid, 1));
        round.AddWordResult(new WordResult("TONE", WordStatus.Valid, 1));
        round.AddWordResult(new WordResult("ZZZ", WordStatus.NotInDictionary, 0));

        round.RemainingWordsByLength().Should().Equal(
            new WordLengthGroup(3, 3, 1),
            new WordLengthGroup(4, 2, 1),
            new WordLengthGroup(5, 1, 0));
    }

    [Fact]
    public void Constructor_FromOfficialRules_IsATournamentRound()
    {
        var round = new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(3), 3, GameMode.Standard);

        round.Setup.Should().Be(GameSetup.Tournament(GameMode.Standard));
    }

    [Fact]
    public void Constructor_FromOtherRules_IsACustomRoundWithThoseRules()
    {
        var round = new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(2), 3, GameMode.Standard);

        round.Setup.Style.Should().Be(PlayStyle.Custom);
        round.Setup.TimerDuration.Should().Be(TimeSpan.FromMinutes(2));
        round.Setup.MinimumWordLength.Should().Be(3);
        round.Setup.HintsEnabled.Should().BeFalse();
    }

    [Fact]
    public void Constructor_FromRulesOutsideTheCustomRules_Throws()
    {
        // M3: a round from non-official rules is Custom, and Custom timers are 1 to 10 whole minutes.
        Action act = () => _ = new GameRound(CreateTestBoard(), TimeSpan.FromSeconds(90), 3, GameMode.Standard);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("timerDuration");
    }

    [Fact]
    public void Constructor_FromRulesWithoutTime_ThrowsArgumentOutOfRangeException()
    {
        Action act = () => _ = new GameRound(CreateTestBoard(), TimeSpan.Zero, 3);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("timerDuration");
    }

    [Fact]
    public void State_SettingPlayingWhilePlaying_DoesNotRestartTheSegment()
    {
        var clock = new ManualTimeProvider();
        var round = new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(3), 3, GameMode.Standard, clock);

        clock.Advance(TimeSpan.FromSeconds(12));
        round.State = GameRoundState.Playing;
        clock.Advance(TimeSpan.FromSeconds(3));

        round.ElapsedPlayTime.Should().Be(TimeSpan.FromSeconds(15));
    }

    private static GameBoard CreateTestBoard()
    {
        string[] letters = ["A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P"];
        BoardCell[][] cells = new BoardCell[4][];
        for (int row = 0; row < 4; row++)
        {
            cells[row] = new BoardCell[4];
            for (int col = 0; col < 4; col++)
            {
                int i = (row * 4) + col;
                cells[row][col] = new BoardCell(letters[i], row, col);
            }
        }

        return new GameBoard(cells);
    }
}
