// <copyright file="BoardGoalTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public sealed class BoardGoalTests
{
    [Fact]
    public void CascadesKeepTheGoldenWordCluePlayable()
    {
        var solver = new BoardSolver(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
        var rules = ArcadeSessionRules.ForLevel(ArcadeCatalog.Default.Worlds[0].Levels[2]);
        var session = new ArcadeSession(rules, new BoardSeed(1234), ShippedWords.Dictionary, solver);
        for (int i = 0; i < 10; i++)
        {
            GameBoard board = session.Board.ToGameBoard();
            string clue = session.Goal!.Word;
            WordPathFinder.TryFind(board, clue, out _).Should().BeTrue(clue);
            string other = solver.Solve(board, rules.MinimumWordLength).Except(session.Words.Select(w => w.Word), StringComparer.Ordinal).First(word => word != clue);
            WordPathFinder.TryFind(board, other, out var path).Should().BeTrue();
            session.Submit([.. path.Select(cell => new TilePosition(cell.Row, cell.Column))]).IsValid.Should().BeTrue();
        }
    }

    [Theory]
    [InlineData(3, ArcadeBoardGoalKind.GoldenWord, ArcadeBoardGoal.GoldenBonus)]
    [InlineData(5, ArcadeBoardGoalKind.LightBoard, ArcadeBoardGoal.LightBonus)]
    public void RealWordsCompleteEachOptionalGoalAndPayItOnce(int level, ArcadeBoardGoalKind kind, int bonus)
    {
        var solver = new BoardSolver(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
        ArcadeLevelDefinition definition = ArcadeCatalog.Default.Worlds[0].Levels[level - 1];
        var session = new ArcadeSession(ArcadeSessionRules.ForLevel(definition), new BoardSeed(777), ShippedWords.Dictionary, solver);
        ArcadeBoardGoal goal = session.Goal!;
        goal.Kind.Should().Be(kind);
        for (int turn = 0; turn < 150 && !goal.Complete; turn++)
        {
            GameBoard board = session.Board.ToGameBoard();
            IEnumerable<string> choices = kind == ArcadeBoardGoalKind.GoldenWord ? [goal.Word] : solver.Solve(board, session.Rules.MinimumWordLength);
            List<TilePosition> best = [];
            int bestNew = -1;
            foreach (string word in choices.Except(session.Words.Select(w => w.Word), StringComparer.Ordinal))
            {
                if (WordPathFinder.TryFind(board, word, out IReadOnlyList<BoardCell> cells))
                {
                    List<TilePosition> path = [.. cells.Select(c => new TilePosition(c.Row, c.Column))];
                    int fresh = path.Count(p => !goal.Lit.Contains(p));
                    if (fresh > bestNew)
                    {
                        best = path;
                        bestNew = fresh;
                    }
                }
            }

            best.Should().NotBeEmpty($"goal {kind}, clue '{goal.Word}', turn {turn}, words {session.Words.Count}");
            int before = session.Score;
            ArcadeWordResult result = session.Submit(best);
            result.IsValid.Should().BeTrue();
            result.PointsAwarded.Should().Be(session.Score - before);
            if (goal.Complete)
            {
                result.CompletedGoal.Should().Be(kind);
                result.PointsAwarded.Should().BeGreaterThanOrEqualTo(bonus);
                goal.Accept(result.Word, best).Should().Be(0);
            }
        }

        goal.Complete.Should().BeTrue();
    }

    [Fact]
    public void TheGoldenWord_IsNeverAQuietWord()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, new BoardSeed(5));
        var goal = new ArcadeBoardGoal(ArcadeBoardGoalKind.GoldenWord, board);

        goal.Refresh(board, new FixedSolver("DYKE", "DYKES", "SEVENTHS"), new HashSet<string>(), 3);

        goal.Word.Should().Be("SEVENTHS", "the game doesn't ask for a word it only accepts");
    }

    private sealed class FixedSolver(params string[] words) : IBoardSolver
    {
        public IReadOnlyList<string> Solve(GameBoard board, int minimumLength) => words;
    }
}
