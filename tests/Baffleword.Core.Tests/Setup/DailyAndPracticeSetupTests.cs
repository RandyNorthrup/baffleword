// <copyright file="DailyAndPracticeSetupTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Setup;

using AwesomeAssertions;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The M4 setups: a Daily is the board of its date under the official Tournament rules, ranked, with no hints; a
/// Practice replays a known board under the same rules, unranked; a board code is a seeded Tournament round with a
/// high-score table of its own.
/// </summary>
public sealed class DailyAndPracticeSetupTests
{
    private static readonly DateOnly _date = new(2026, 10, 20);

    [Theory]
    [InlineData(GameMode.Standard, 180, 3)]
    [InlineData(GameMode.BigBoard, 180, 4)]
    [InlineData(GameMode.SuperBoard, 240, 4)]
    public void ADaily_IsTheBoardOfItsDate_UnderTheOfficialTournamentRules(GameMode board, int timerSeconds, int minimumLength)
    {
        GameSetup daily = GameSetup.Daily(board, _date);

        daily.Style.Should().Be(PlayStyle.Daily);
        daily.Board.Should().Be(board);
        daily.DailyDate.Should().Be(_date);
        daily.BoardSeed.Should().Be(DailySeed.For(_date, board));
        daily.Variants.Should().Be(GameVariants.None);
        daily.TimerDuration.Should().Be(TimeSpan.FromSeconds(timerSeconds));
        daily.MinimumWordLength.Should().Be(minimumLength);
        daily.HintsEnabled.Should().BeFalse("hints never appear in Daily");
        daily.IsRanked.Should().BeTrue();
        daily.IsSeeded.Should().BeFalse();
        daily.Should().NotBe(GameSetup.Daily(board, _date.AddDays(1)), "each date is its own Daily");
    }

    [Fact]
    public void ADaily_WithoutItsDate_IsRefused()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Daily, GameVariants.None, DailySeed.For(_date, GameMode.Standard), TimeSpan.FromMinutes(3), 3);

        act.Should().Throw<ArgumentException>().WithParameterName("dailyDate").WithMessage("A Daily setup needs its date.*");
    }

    [Fact]
    public void ADaily_WithAnotherBoardsSeed_IsRefused()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Daily, GameVariants.None, new BoardSeed(42UL), TimeSpan.FromMinutes(3), 3, dailyDate: _date);

        act.Should().Throw<ArgumentException>().WithParameterName("boardSeed")
            .WithMessage($"The Standard Daily of 2026-10-20 plays seed {DailySeed.For(_date, GameMode.Standard).Code}, not 000000000001A.*");
    }

    [Fact]
    public void ADaily_WithTheSeededVariant_IsRefused()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Daily, GameVariants.Seeded, DailySeed.For(_date, GameMode.Standard), TimeSpan.FromMinutes(3), 3, dailyDate: _date);

        act.Should().Throw<ArgumentException>().WithParameterName("variants");
    }

    [Fact]
    public void ADaily_WithOtherRules_IsRefused_WithTheOfficialTimer()
    {
        Action act = () => _ = new GameSetup(GameMode.SuperBoard, PlayStyle.Daily, GameVariants.None, DailySeed.For(_date, GameMode.SuperBoard), TimeSpan.FromMinutes(3), 4, dailyDate: _date);

        act.Should().Throw<ArgumentException>().WithParameterName("timerDuration")
            .WithMessage("A Daily round on the SuperBoard board uses the official 4:00 timer, not 3:00.*");
    }

    [Theory]
    [InlineData(PlayStyle.Tournament)]
    [InlineData(PlayStyle.Practice)]
    public void OnlyADaily_HasADate(PlayStyle style)
    {
        GameSetup official = GameSetup.Tournament(GameMode.Standard);
        GameVariants variants = style == PlayStyle.Practice ? GameVariants.Seeded : GameVariants.None;
        BoardSeed? seed = style == PlayStyle.Practice ? new BoardSeed(1UL) : null;

        Action act = () => _ = new GameSetup(GameMode.Standard, style, variants, seed, official.TimerDuration, official.MinimumWordLength, dailyDate: _date);

        act.Should().Throw<ArgumentException>().WithParameterName("dailyDate");
    }

    [Fact]
    public void APractice_ReplaysAKnownBoard_UnrankedUnderTheOfficialRules()
    {
        BoardSeed seed = DailySeed.For(_date, GameMode.BigBoard);

        GameSetup practice = GameSetup.Practice(GameMode.BigBoard, seed);

        practice.Style.Should().Be(PlayStyle.Practice);
        practice.BoardSeed.Should().Be(seed);
        practice.IsSeeded.Should().BeTrue();
        practice.TimerDuration.Should().Be(TimeSpan.FromMinutes(3));
        practice.MinimumWordLength.Should().Be(4);
        practice.HintsEnabled.Should().BeFalse();
        practice.IsRanked.Should().BeFalse("Practice never enters a table or the Daily records");
        practice.DailyDate.Should().BeNull();
    }

    [Fact]
    public void APractice_WithoutABoard_IsRefused()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Practice, GameVariants.None, null, TimeSpan.FromMinutes(3), 3);

        act.Should().Throw<ArgumentException>().WithParameterName("boardSeed").WithMessage("A Practice round replays a known board*");
    }

    [Fact]
    public void APractice_WithHints_IsRefused()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Practice, GameVariants.Seeded, new BoardSeed(1UL), TimeSpan.FromMinutes(3), 3, hintsEnabled: true);

        act.Should().Throw<ArgumentException>().WithParameterName("hintsEnabled");
    }

    [Fact]
    public void ABoardCodeRound_HasTheSeededTable_NeverThePlainTournamentTable()
    {
        GameSetup coded = GameSetup.Tournament(GameMode.BigBoard, new BoardSeed(99UL));

        HighScoreTable.For(coded).Should().Be(HighScoreTable.Seeded(GameMode.BigBoard));
        HighScoreTable.Seeded(GameMode.BigBoard).Should().NotBe(HighScoreTable.Tournament(GameMode.BigBoard));
        HighScoreTable.For(GameSetup.Tournament(GameMode.BigBoard, new BoardSeed(1UL))).Should().Be(HighScoreTable.Seeded(GameMode.BigBoard), "every code of a board shares one table, each score keeping its code");
    }
}
