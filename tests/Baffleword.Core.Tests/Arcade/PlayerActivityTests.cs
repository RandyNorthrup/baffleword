// <copyright file="PlayerActivityTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>What a finished board gives: its experience, and its share of each daily quest.</summary>
public sealed class PlayerActivityTests
{
    private static readonly PlayerActivity _round = new("round-1", new DateOnly(2026, 12, 24), Finds: 12, Score: 2_450, LongFinds: 4, Spells: 2, Coins: 35, Cleared: true, Thawed: 6);

    [Theory]
    [InlineData("finds", 12)]
    [InlineData("score", 2_450)]
    [InlineData("long", 4)]
    [InlineData("rounds", 1)]
    [InlineData("thaw", 6)]
    [InlineData("spells", 2)]
    [InlineData("coins", 35)]
    [InlineData("cleared", 1)]
    [InlineData("juggling", 0)]
    public void EachQuest_CountsItsOwnShareOfTheBoard(string counter, int amount) => _round.Amount(counter).Should().Be(amount);

    [Fact]
    public void ABoardWithoutAFind_IsNoRound_AndGivesNoExperience()
    {
        PlayerActivity idle = _round with { Finds = 0, Cleared = false };

        idle.Amount("rounds").Should().Be(0);
        idle.Amount("cleared").Should().Be(0);
        idle.Experience.Should().Be(0);
    }

    [Fact]
    public void Experience_CountsFindsScoreAndTheClear_EachUpToALimit()
    {
        _round.Experience.Should().Be(10 + (2 * 12) + 24 + 20);
        (_round with { Finds = 900, Score = 1_000_000, Cleared = false }).Experience.Should().Be(10 + 200 + 50, "one enormous board can't level a player up on its own");
    }
}
