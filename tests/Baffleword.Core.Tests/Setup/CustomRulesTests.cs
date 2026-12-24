// <copyright file="CustomRulesTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Setup;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The Custom validation matrix: every board takes a timer of 1 to 10 whole minutes or none, and a minimum word length
/// of 3 to 5 that the board can hold. Anything else is refused by the rules and by <see cref="GameSetup"/> itself.
/// </summary>
public sealed class CustomRulesTests
{
    public static TheoryData<GameMode, int, int, bool> Matrix()
    {
        var data = new TheoryData<GameMode, int, int, bool>();
        int[] timers = [-1, 0, 1, 2, 5, 9, 10, 11, 15];
        int[] lengths = [2, 3, 4, 5, 6, 7];
        foreach (GameMode board in Enum.GetValues<GameMode>())
        {
            foreach (int timer in timers)
            {
                foreach (int length in lengths)
                {
                    // -1 stands for "no timer".
                    bool timerOk = timer == -1 || timer is >= 1 and <= 10;
                    bool lengthOk = length is >= 3 and <= 5;
                    data.Add(board, timer, length, timerOk && lengthOk);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void Validate_AcceptsExactlyTheCustomRules(GameMode board, int timerMinutes, int minimumWordLength, bool valid)
    {
        TimeSpan? timer = timerMinutes == -1 ? null : TimeSpan.FromMinutes(timerMinutes);

        bool rulesSay = CustomRules.Validate(board, timer, minimumWordLength).Count == 0;
        Func<GameSetup> create = () => GameSetup.Custom(board, timer, minimumWordLength, hintsEnabled: true);

        rulesSay.Should().Be(valid);
        if (valid)
        {
            create.Should().NotThrow().Which.MinimumWordLength.Should().Be(minimumWordLength);
        }
        else
        {
            create.Should().Throw<ArgumentException>("the setup itself refuses rules the Custom screen cannot offer");
        }
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void MinimumWordLengths_AreThreeToFive_OnEveryBoard(GameMode board)
    {
        CustomRules.MinimumWordLengths(board).Should().Equal(3, 4, 5);
    }

    [Fact]
    public void MinimumLengthSix_IsRefused_WithAReason()
    {
        CustomRules.CheckMinimumWordLength(GameMode.SuperBoard, 6).Should().Be(
            "A Custom round on the SuperBoard board needs a minimum word length of 3 to 5 letters, not 6.");
        Action act = () => GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(5), 6, hintsEnabled: false);
        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("minimumWordLength");
    }

    [Theory]
    [InlineData(90)]
    [InlineData(630)]
    [InlineData(30)]
    public void TimersThatAreNotWholeMinutes_AreRefused(int seconds)
    {
        CustomRules.CheckTimer(TimeSpan.FromSeconds(seconds)).Should().StartWith("A Custom round's timer is 1 to 10 whole minutes, or no timer");
        Action act = () => GameSetup.Custom(GameMode.Standard, TimeSpan.FromSeconds(seconds), 3, hintsEnabled: false);
        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("timerDuration");
    }

    [Fact]
    public void Validate_ListsEveryProblem()
    {
        CustomRules.Validate(GameMode.Standard, TimeSpan.FromMinutes(12), 6).Should().HaveCount(2);
    }

    [Fact]
    public void TimerMinutes_AreOneToTen()
    {
        CustomRules.TimerMinutes.Should().Equal(Enumerable.Range(1, 10));
    }
}
