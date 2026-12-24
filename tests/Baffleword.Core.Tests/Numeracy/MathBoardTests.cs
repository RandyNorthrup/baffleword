// <copyright file="MathBoardTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Numeracy;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Numeracy;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Moq;
using Xunit;

public sealed class MathBoardTests
{
    private static readonly MathBoardFactory _factory = new(Mock.Of<IBoardGenerator>(), Mock.Of<IBoardSolver>(), new ScoringService());

    [Theory]
    [InlineData("2+3×4", 14)]
    [InlineData("12÷3+7", 11)]
    [InlineData("2−3×4", -10)]
    public void ArithmeticUsesWholeNumbersAndRealPrecedence(string expression, int expected)
    {
        MathExpression.TryEvaluate(expression, MathDifficulty.Hard, out int value).Should().BeTrue();
        value.Should().Be(expected);
    }

    [Theory]
    [InlineData("1÷0")]
    [InlineData("2÷3×3")]
    [InlineData("01+2")]
    [InlineData("1+")]
    [InlineData("1++2")]
    [InlineData("1234")]
    public void IncompleteOrInvalidExpressionsCannotScore(string expression)
    {
        MathExpression.TryEvaluate(expression, MathDifficulty.Hard, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(MathPuzzleMode.SumHunt)]
    [InlineData(MathPuzzleMode.EquationPath)]
    [InlineData(MathPuzzleMode.MakeTheTarget)]
    public void EverySizeAndDifficultyDealsReachableGoals(MathPuzzleMode mode)
    {
        foreach (MathDifficulty difficulty in Enum.GetValues<MathDifficulty>())
        {
            for (int size = 4; size <= 6; size++)
            {
                for (ulong seed = 0; seed < 6; seed++)
                {
                    MathRound round = _factory.Create(mode, size, difficulty, new BoardSeed(seed));
                    round.Goal.Should().BePositive();
                    round.Hint().Should().NotBeNull();
                    round.Board.Rows.Should().Be(size);
                }
            }
        }
    }

    [Theory]
    [InlineData(MathPractice.Kids)]
    [InlineData(MathPractice.MakeTen)]
    [InlineData(MathPractice.AddToTwenty)]
    [InlineData(MathPractice.TimesTables)]
    public void PracticeAlwaysDealsFourByFourAndOffersARealStart(MathPractice practice)
    {
        for (ulong seed = 0; seed < 30; seed++)
        {
            MathRound round = _factory.Create(MathPuzzleMode.WordSums, 6, MathDifficulty.Hard, new BoardSeed(seed), practice);
            round.Board.Rows.Should().Be(4);
            round.Goal.Should().BePositive();
            round.Hint().Should().NotBeNull();
            if (practice == MathPractice.MakeTen)
            {
                round.Targets.Should().Equal(10);
                round.Goal.Should().Be(6);
            }
        }
    }

    [Theory]
    [InlineData("2+2×3=8", true)]
    [InlineData("2×3+2=8", false)]
    [InlineData("1+2×3=9", false)]
    public void PrecedenceMedalRequiresAnEquationThatDependsOnPrecedence(string equation, bool needed)
    {
        MathExpression.RequiresPrecedence(equation).Should().Be(needed);
    }

    [Fact]
    public void VersionOneBoardAndTargetsAreStable()
    {
        var code = new MathBoardCode(MathPuzzleMode.SumHunt, 4, MathDifficulty.Medium, MathPractice.None, new BoardSeed(42));
        MathBoardCode.TryParse(code.ToString(), out MathBoardCode? decoded).Should().BeTrue();
        decoded.Should().Be(code);
        MathBoardCode.TryParse(code.ToString().Replace("S4", "S5", StringComparison.Ordinal), out _).Should().BeFalse();
        MathRound round = _factory.Create(code.Mode, code.Size, code.Difficulty, code.Seed);
        string.Join(",", round.Targets).Should().Be("7,13,26,28,37,50");
        string.Concat(round.Board.AllCells.Select(c => c.Letter)).Should().Be("7432891719298824");
    }

    [Fact]
    public void ABoardCode_WithRulesTheGameDoesntPlay_IsRefused_ThoughItsCheckCharacterFits()
    {
        var seed = new BoardSeed(42);
        MathBoardCode[] refused =
        [
            new(MathPuzzleMode.SumHunt, 3, MathDifficulty.Easy, MathPractice.None, seed),
            new(MathPuzzleMode.SumHunt, 7, MathDifficulty.Easy, MathPractice.None, seed),
            new(MathPuzzleMode.SumHunt, 5, MathDifficulty.Easy, MathPractice.MakeTen, seed),
            new(MathPuzzleMode.SumHunt, 4, MathDifficulty.Hard, MathPractice.MakeTen, seed),
            new(MathPuzzleMode.MakeTheTarget, 4, MathDifficulty.Easy, MathPractice.MakeTen, seed),
            new(MathPuzzleMode.SumHunt, 4, MathDifficulty.Easy, MathPractice.TimesTables, seed),
        ];

        refused.Should().AllSatisfy(code => MathBoardCode.TryParse(code.ToString(), out _).Should().BeFalse($"{code} isn't a board the game deals"));
        var practice = new MathBoardCode(MathPuzzleMode.MakeTheTarget, 4, MathDifficulty.Easy, MathPractice.TimesTables, seed);
        MathBoardCode.TryParse($" {string.Concat(practice.ToString().Select(char.ToLowerInvariant))} ", out MathBoardCode? read).Should().BeTrue("a code is read however it is typed");
        read.Should().Be(practice);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("M1-S4EN")]
    [InlineData("M2-S4EN-0000000000000-0")]
    [InlineData("M1-S4EN-0000000000000-0-0")]
    [InlineData("M1-S4E-0000000000000-0")]
    [InlineData("M1-S4EN-000-0")]
    [InlineData("M1-S4EN-0000000000000-00")]
    public void ATextThatIsNoBoardCode_IsRefused(string? text) => MathBoardCode.TryParse(text, out _).Should().BeFalse();

    [Fact]
    public void ARepeatedOrForeignTileCannotScore()
    {
        MathRound round = _factory.Create(MathPuzzleMode.SumHunt, 4, MathDifficulty.Easy, new BoardSeed(42));
        BoardCell first = round.Board[0, 0];
        round.Submit([first, first]).Should().Contain("once");
        round.Submit([first, new BoardCell("2", 0, 1)]).Should().Contain("once");
        round.Score.Should().Be(0);
    }
}
