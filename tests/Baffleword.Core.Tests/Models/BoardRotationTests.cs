// <copyright file="BoardRotationTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Models;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// Rotating the board moves where each cell is shown, a quarter turn clockwise at a time, and never which cells are
/// adjacent: adjacency always uses the logical row and column.
/// </summary>
public sealed class BoardRotationTests
{
    [Theory]
    [InlineData(0, 0, 0, 0, 0)]
    [InlineData(1, 0, 0, 0, 3)]
    [InlineData(2, 0, 0, 3, 3)]
    [InlineData(3, 0, 0, 3, 0)]
    [InlineData(1, 0, 3, 3, 3)]
    [InlineData(1, 3, 3, 3, 0)]
    [InlineData(1, 3, 0, 0, 0)]
    [InlineData(1, 1, 2, 2, 2)]
    [InlineData(2, 1, 2, 2, 1)]
    [InlineData(3, 1, 2, 1, 1)]
    [InlineData(4, 1, 2, 1, 2)]
    [InlineData(-1, 1, 2, 1, 1)]
    public void ToDisplay_TurnsTheBoardClockwise(int quarterTurns, int row, int column, int shownRow, int shownColumn)
    {
        // One clockwise quarter turn moves the top row to the right-hand column.
        BoardRotation.ToDisplay(row, column, 4, 4, quarterTurns).Should().Be((shownRow, shownColumn));
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(4, 1)]
    [InlineData(4, 2)]
    [InlineData(4, 3)]
    [InlineData(5, 1)]
    [InlineData(6, 3)]
    public void ToLogical_UndoesToDisplay_ForEveryCell(int size, int quarterTurns)
    {
        for (int row = 0; row < size; row++)
        {
            for (int column = 0; column < size; column++)
            {
                (int shownRow, int shownColumn) = BoardRotation.ToDisplay(row, column, size, size, quarterTurns);
                BoardRotation.ToLogical(shownRow, shownColumn, size, size, quarterTurns).Should().Be((row, column));
            }
        }
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(4, 1)]
    [InlineData(4, 2)]
    [InlineData(4, 3)]
    [InlineData(5, 1)]
    [InlineData(5, 3)]
    [InlineData(6, 2)]
    [InlineData(6, 3)]
    public void Rotation_IsABijection_AndKeepsEveryPairsAdjacency(int size, int quarterTurns)
    {
        List<(int Row, int Column)> cells = [.. Enumerable.Range(0, size * size).Select(i => (i / size, i % size))];
        var shown = cells.Select(cell => BoardRotation.ToDisplay(cell.Row, cell.Column, size, size, quarterTurns)).ToList();

        shown.Should().OnlyHaveUniqueItems("every shown cell holds exactly one tile");
        for (int a = 0; a < cells.Count; a++)
        {
            for (int b = 0; b < cells.Count; b++)
            {
                bool logical = Adjacent(cells[a], cells[b]);
                bool display = Adjacent(shown[a], shown[b]);
                display.Should().Be(logical, $"{cells[a]} and {cells[b]} touch exactly when their turned cells do");
            }
        }
    }

    [Fact]
    public void ARectangularBoard_SwapsItsShownRowsAndColumns_OnAnOddTurn()
    {
        BoardRotation.DisplaySize(3, 5, 1).Should().Be((5, 3));
        BoardRotation.DisplaySize(3, 5, 2).Should().Be((3, 5));
        BoardRotation.ToDisplay(0, 4, 3, 5, 1).Should().Be((4, 2));
        BoardRotation.ToLogical(4, 2, 3, 5, 1).Should().Be((0, 4));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 1)]
    [InlineData(10, 2)]
    [InlineData(-1, 3)]
    [InlineData(-6, 2)]
    public void Normalize_BringsAnyTurnCountIntoZeroToThree(int quarterTurns, int normalized)
    {
        BoardRotation.Normalize(quarterTurns).Should().Be(normalized);
    }

    [Fact]
    public void ToDisplay_RejectsCellsOffTheBoard()
    {
        Action act = () => BoardRotation.ToDisplay(4, 0, 4, 4, 1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static bool Adjacent((int Row, int Column) a, (int Row, int Column) b) =>
        a != b && Math.Abs(a.Row - b.Row) <= 1 && Math.Abs(a.Column - b.Column) <= 1;
}
