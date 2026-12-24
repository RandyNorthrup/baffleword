// <copyright file="CasualAndCustomSetupTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Setup;

using AwesomeAssertions;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// M3 play styles: Casual is untimed on the board's official minimum length with hints; Custom takes the player's
/// board, a 1-10 minute timer or none, a minimum length of 3-5 and a hints choice. Both are unranked, and only they
/// may have hints.
/// </summary>
public sealed class CasualAndCustomSetupTests
{
    [Theory]
    [InlineData(GameMode.Standard, 3)]
    [InlineData(GameMode.BigBoard, 4)]
    [InlineData(GameMode.SuperBoard, 4)]
    public void Casual_IsUntimed_OnTheOfficialMinimumLength_WithHints_AndUnranked(GameMode board, int official)
    {
        GameSetup casual = GameSetup.Casual(board);

        casual.Style.Should().Be(PlayStyle.Casual);
        casual.Board.Should().Be(board);
        casual.TimerDuration.Should().BeNull();
        casual.IsTimed.Should().BeFalse();
        casual.MinimumWordLength.Should().Be(official);
        casual.HintsEnabled.Should().BeTrue();
        casual.IsRanked.Should().BeFalse();
        casual.Variants.Should().Be(GameVariants.None);
        casual.BoardSeed.Should().BeNull();
    }

    [Fact]
    public void Casual_WithATimer_IsRejected()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Casual, GameVariants.None, null, TimeSpan.FromMinutes(3), 3, hintsEnabled: true);

        act.Should().Throw<ArgumentException>().WithParameterName("timerDuration").WithMessage("A Casual round has no timer*");
    }

    [Fact]
    public void Casual_WithAnotherMinimumLength_IsRejected()
    {
        Action act = () => _ = new GameSetup(GameMode.BigBoard, PlayStyle.Casual, GameVariants.None, null, null, 3, hintsEnabled: true);

        act.Should().Throw<ArgumentException>().WithParameterName("minimumWordLength").WithMessage("A Casual round on the BigBoard board counts words of 4*");
    }

    [Theory]
    [InlineData(PlayStyle.Tournament, true)]
    [InlineData(PlayStyle.Daily, true)]
    [InlineData(PlayStyle.Arcade, true)]
    [InlineData(PlayStyle.Casual, false)]
    [InlineData(PlayStyle.Custom, false)]
    [InlineData(PlayStyle.Practice, false)]
    public void IsRankedStyle_IsFalseForCasualCustomAndPractice(PlayStyle style, bool ranked)
    {
        GameSetup.IsRankedStyle(style).Should().Be(ranked);
        GameSetup.AllowsHints(style).Should().Be(style is PlayStyle.Casual or PlayStyle.Custom, "hints are only ever allowed in Casual and Custom");
    }

    [Fact]
    public void Tournament_IsRanked_AndNeverHasHints()
    {
        GameSetup tournament = GameSetup.Tournament(GameMode.Standard);

        tournament.IsRanked.Should().BeTrue();
        tournament.HintsEnabled.Should().BeFalse();
        Action withHints = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Tournament, GameVariants.None, null, TimeSpan.FromMinutes(3), 3, hintsEnabled: true);
        withHints.Should().Throw<ArgumentException>().WithParameterName("hintsEnabled").WithMessage("Hints are only allowed in Casual and Custom rounds, not Tournament.*");
    }

    [Fact]
    public void Daily_NeverHasHints()
    {
        var date = new DateOnly(2026, 10, 20);
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Daily, GameVariants.None, DailySeed.For(date, GameMode.Standard), TimeSpan.FromMinutes(3), 3, hintsEnabled: true, dailyDate: date);

        act.Should().Throw<ArgumentException>().WithParameterName("hintsEnabled");
    }

    [Fact]
    public void Custom_KeepsThePlayersRules_AndIsUnranked()
    {
        GameSetup custom = GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(10), 5, hintsEnabled: false);

        custom.Style.Should().Be(PlayStyle.Custom);
        custom.Board.Should().Be(GameMode.SuperBoard);
        custom.TimerDuration.Should().Be(TimeSpan.FromMinutes(10));
        custom.MinimumWordLength.Should().Be(5);
        custom.HintsEnabled.Should().BeFalse();
        custom.IsRanked.Should().BeFalse();
    }

    [Fact]
    public void Custom_WithNoTimer_IsUntimed()
    {
        GameSetup custom = GameSetup.Custom(GameMode.BigBoard, timerDuration: null, 3, hintsEnabled: true);

        custom.IsTimed.Should().BeFalse();
        custom.TimerDuration.Should().BeNull();
    }

    [Fact]
    public void DefaultCustomSetup_IsTheStandardBoard_ThreeMinutes_OfficialLength_HintsOn()
    {
        CustomRules.DefaultSetup.Should().Be(GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(3), 3, hintsEnabled: true));
    }

    [Fact]
    public void ForRules_NonOfficialRules_AreACustomSetupWithoutHints()
    {
        GameSetup.ForRules(GameMode.BigBoard, TimeSpan.FromMinutes(5), 3).Should().Be(GameSetup.Custom(GameMode.BigBoard, TimeSpan.FromMinutes(5), 3, hintsEnabled: false));
    }
}
