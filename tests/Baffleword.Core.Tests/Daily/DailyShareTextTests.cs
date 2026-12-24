// <copyright file="DailyShareTextTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Daily;

using System.Globalization;
using System.Text;
using AwesomeAssertions;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// The exact text Share copies after a Daily: four plain lines, no spoilers, and every figure in words as well as in
/// squares, so it reads the same where emoji don't render.
/// </summary>
public sealed class DailyShareTextTests
{
    private const string Green = "\U0001F7E9";
    private const string Yellow = "\U0001F7E8";
    private const string White = "⬜";
    private const string Fire = "\U0001F525";

    private static readonly DateOnly _date = new(2026, 10, 20);

    [Fact]
    public void TheShareText_IsExactlyFourPlainLines()
    {
        DailyResult result = Result(GameMode.Standard, score: 47, found: 18, total: 52, longest: "STRAIN");

        string text = DailyShareText.Build(result, streak: 5);

        text.Should().Be(
            "Baffleword Daily 2026-10-20 · 4×4\n"
            + "47 pts · 18/52 words (35%)\n"
            + Green + Green + Yellow + White + White + White + "\n"
            + "Longest: 6 letters · Streak " + Fire + " 5");
    }

    [Theory]
    [InlineData(GameMode.Standard, "4×4")]
    [InlineData(GameMode.BigBoard, "5×5")]
    [InlineData(GameMode.SuperBoard, "6×6")]
    public void TheFirstLine_NamesTheDateAndTheBoardSize(GameMode board, string size)
    {
        string text = DailyShareText.Build(Result(board, 10, 5, 50, "WORD"), 1);

        Lines(text)[0].Should().Be("Baffleword Daily 2026-10-20 · " + size);
    }

    [Fact]
    public void TheText_NeverGivesAWayAWordTheBoardOrItsCode()
    {
        DailyResult result = Result(GameMode.BigBoard, score: 120, found: 30, total: 90, longest: "QUARTZITE");

        string text = DailyShareText.Build(result, streak: 12);

        text.Should().NotContain("QUARTZITE").And.NotContainEquivalentOf("quartz", "the longest word is shown by its length only");
        text.Should().NotContain(result.Seed.Code).And.NotContain(result.Code.Text, "the board itself is never shared");
        text.Should().Contain("Longest: 9 letters");
        text.Should().NotContain("\r", "lines are separated by LF only");
    }

    [Fact]
    public void WithoutEmoji_EveryFigureStillReads()
    {
        // Where emoji don't render they vanish or become boxes: everything the squares and the flame say is in words.
        DailyResult result = Result(GameMode.SuperBoard, score: 213, found: 41, total: 120, longest: "TRAINERS");

        string plain = WithoutEmoji(DailyShareText.Build(result, streak: 30));

        plain.Should().Contain("Baffleword Daily 2026-10-20 · 6×6")
            .And.Contain("213 pts · 41/120 words (34%)")
            .And.Contain("Longest: 8 letters")
            .And.Contain("Streak").And.Contain("30");
        Lines(plain).Should().HaveCount(4, "the squares sit on a line of their own, so losing them never joins two lines");
    }

    [Theory]
    [InlineData(0, 52, 0)]
    [InlineData(1, 52, 0)]
    [InlineData(9, 52, 1)]
    [InlineData(26, 52, 3)]
    [InlineData(51, 52, 5)]
    [InlineData(52, 52, 6)]
    [InlineData(5, 6, 5)]
    public void TheSquares_FillOneSixthOfTheBoardEach(int found, int total, int whole)
    {
        string squares = DailyShareText.SquaresFor(found, total);

        bool begun = (found * 6) % total != 0;
        string expected = string.Concat(Enumerable.Repeat(Green, whole))
            + (begun ? Yellow : string.Empty)
            + string.Concat(Enumerable.Repeat(White, 6 - whole - (begun ? 1 : 0)));
        squares.Should().Be(expected);
        SquareCount(squares).Should().Be(6);
    }

    [Fact]
    public void ABoardWithNoWords_ShowsSixEmptySquares_AndZeroPercent()
    {
        DailyShareText.SquaresFor(0, 0).Should().Be(string.Concat(Enumerable.Repeat(White, 6)));
        DailyShareText.Percent(0, 0).Should().Be(0);
    }

    [Theory]
    [InlineData(18, 52, 35)]
    [InlineData(1, 8, 13)]
    [InlineData(1, 200, 1)]
    [InlineData(1, 201, 0)]
    [InlineData(52, 52, 100)]
    public void ThePercentage_IsRoundedHalfUp(int found, int total, int percent)
    {
        DailyShareText.Percent(found, total).Should().Be(percent);
    }

    [Fact]
    public void OnePoint_IsSingular_AndAnEmptyRound_SaysSo()
    {
        string one = DailyShareText.Build(Result(GameMode.Standard, score: 1, found: 1, total: 40, longest: "CAT"), streak: 0);
        string none = DailyShareText.Build(Result(GameMode.Standard, score: 0, found: 0, total: 40, longest: string.Empty), streak: 0);

        Lines(one)[1].Should().Be("1 pt · 1/40 words (3%)");
        Lines(none)[1].Should().Be("0 pts · 0/40 words (0%)");
        Lines(none)[3].Should().Be("Longest: none");
    }

    [Fact]
    public void NoStreak_LeavesTheStreakOut()
    {
        string text = DailyShareText.Build(Result(GameMode.Standard, 47, 18, 52, "STRAIN"), streak: 0);

        Lines(text)[3].Should().Be("Longest: 6 letters");
        text.Should().NotContain(Fire);
    }

    [Fact]
    public void ANegativeStreak_IsRefused()
    {
        Action act = () => DailyShareText.Build(Result(GameMode.Standard, 1, 1, 1, "CAT"), streak: -1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static DailyResult Result(GameMode board, int score, int found, int total, string longest) => new(
        _date,
        board,
        DailySeed.For(_date, board),
        DailyOutcome.Completed,
        score,
        found,
        total,
        longest,
        new DateTime(2026, 10, 20, 18, 0, 0, DateTimeKind.Utc),
        new DateTime(2026, 10, 20, 18, 3, 0, DateTimeKind.Utc));

    private static string[] Lines(string text) => text.Split('\n');

    private static int SquareCount(string squares) => new StringInfo(squares).LengthInTextElements;

    private static string WithoutEmoji(string text)
    {
        var plain = new StringBuilder();
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (rune.Value < 0x2000 || rune.Value is 0x00B7 or 0x00D7)
            {
                plain.Append(rune.ToString());
            }
        }

        return plain.ToString();
    }
}
