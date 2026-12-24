// <copyright file="WordPathFinderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Services;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Xunit;

/// <summary>
/// The path a hint shows: adjacent tiles, each once, never blocked, with two-letter tiles matching both letters.
/// </summary>
public sealed class WordPathFinderTests
{
    [Fact]
    public void TryFind_ReturnsTheTilesInTracingOrder()
    {
        GameBoard board = Board(["S", "T", "A", "R"], ["E", "N", "I", "L"], ["T", "O", "P", "S"], ["D", "Qu", "E", "R"]);

        WordPathFinder.TryFind(board, "stain", out IReadOnlyList<BoardCell> path).Should().BeTrue();

        path.Select(cell => (cell.Row, cell.Column)).Should().Equal((0, 0), (0, 1), (0, 2), (1, 2), (1, 1));
    }

    [Fact]
    public void TryFind_MatchesATwoLetterTileAsBothLetters()
    {
        GameBoard board = Board(["S", "T", "A", "R"], ["E", "N", "I", "L"], ["T", "O", "P", "S"], ["D", "Qu", "E", "R"]);

        WordPathFinder.TryFind(board, "QUOTE", out IReadOnlyList<BoardCell> path).Should().BeTrue();

        path.Select(cell => cell.Letter).Should().Equal("QU", "O", "T", "E");
    }

    [Fact]
    public void TryFind_NeverUsesATileTwice_OrABlockedTile()
    {
        BoardCell[][] cells =
        [
            [new BoardCell("A", 0, 0), new BoardCell("B", 0, 1)],
            [new BoardCell("X", 1, 0, isBlocked: true), new BoardCell("A", 1, 1)],
        ];
        var board = new GameBoard(cells);

        WordPathFinder.TryFind(board, "ABA", out IReadOnlyList<BoardCell> twice).Should().BeTrue();
        twice.Select(cell => (cell.Row, cell.Column)).Should().OnlyHaveUniqueItems();
        WordPathFinder.TryFind(board, "ABAB", out _).Should().BeFalse("B is there only once");
        WordPathFinder.TryFind(board, "AX", out _).Should().BeFalse("a blocked tile is never part of a word");
    }

    [Fact]
    public void TryFind_AWordThatIsNotOnTheBoard_FindsNothing()
    {
        GameBoard board = Board(["S", "T"], ["A", "R"]);

        WordPathFinder.TryFind(board, "ZEBRA", out IReadOnlyList<BoardCell> path).Should().BeFalse();
        path.Should().BeEmpty();
        WordPathFinder.TryFind(board, "  ", out _).Should().BeFalse();
    }

    private static GameBoard Board(params string[][] rows) =>
        new([.. rows.Select((row, r) => row.Select((letter, c) => new BoardCell(letter, r, c)).ToArray())]);
}
