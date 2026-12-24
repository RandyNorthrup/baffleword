// <copyright file="BoardRotation.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Models;

/// <summary>
/// Maps board cells between their logical position (the row and column every rule uses) and where they are shown after
/// the player turns the board clockwise in quarter turns, as they would turn a physical tray. Rotating never changes
/// which cells are adjacent: words, selection and scoring always use the logical position.
/// </summary>
public static class BoardRotation
{
    /// <summary>
    /// The number of quarter turns in a full turn.
    /// </summary>
    public const int QuarterTurnsPerTurn = 4;

    /// <summary>
    /// The angle of one quarter turn, in degrees.
    /// </summary>
    public const double DegreesPerQuarterTurn = 90.0;

    /// <summary>
    /// Brings any number of clockwise quarter turns (negative for anticlockwise) into 0 to 3.
    /// </summary>
    /// <param name="quarterTurns">The quarter turns.</param>
    /// <returns>The equivalent number of clockwise quarter turns, from 0 to 3.</returns>
    public static int Normalize(int quarterTurns) =>
        ((quarterTurns % QuarterTurnsPerTurn) + QuarterTurnsPerTurn) % QuarterTurnsPerTurn;

    /// <summary>
    /// Gets the shown size of a board turned by <paramref name="quarterTurns"/>: an odd number of turns swaps rows and
    /// columns.
    /// </summary>
    /// <param name="rows">The board's logical rows.</param>
    /// <param name="columns">The board's logical columns.</param>
    /// <param name="quarterTurns">The clockwise quarter turns.</param>
    /// <returns>The shown rows and columns.</returns>
    public static (int Rows, int Columns) DisplaySize(int rows, int columns, int quarterTurns)
    {
        ValidateSize(rows, columns);
        return Normalize(quarterTurns) % 2 == 0 ? (rows, columns) : (columns, rows);
    }

    /// <summary>
    /// Gets where a cell is shown on a board turned clockwise by <paramref name="quarterTurns"/>. One quarter turn
    /// moves the top row to the right-hand column: the cell at (row, column) is shown at (column, rows - 1 - row).
    /// </summary>
    /// <param name="row">The cell's logical row.</param>
    /// <param name="column">The cell's logical column.</param>
    /// <param name="rows">The board's logical rows.</param>
    /// <param name="columns">The board's logical columns.</param>
    /// <param name="quarterTurns">The clockwise quarter turns.</param>
    /// <returns>The shown row and column.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The board size or the cell is out of range.</exception>
    public static (int Row, int Column) ToDisplay(int row, int column, int rows, int columns, int quarterTurns)
    {
        ValidateCell(row, column, rows, columns);
        return Normalize(quarterTurns) switch
        {
            1 => (column, rows - 1 - row),
            2 => (rows - 1 - row, columns - 1 - column),
            3 => (columns - 1 - column, row),
            _ => (row, column),
        };
    }

    /// <summary>
    /// Gets the logical cell shown at a position on a board turned clockwise by <paramref name="quarterTurns"/>: the
    /// inverse of <see cref="ToDisplay"/>.
    /// </summary>
    /// <param name="displayRow">The shown row.</param>
    /// <param name="displayColumn">The shown column.</param>
    /// <param name="rows">The board's logical rows.</param>
    /// <param name="columns">The board's logical columns.</param>
    /// <param name="quarterTurns">The clockwise quarter turns.</param>
    /// <returns>The logical row and column.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The board size or the shown position is out of range.</exception>
    public static (int Row, int Column) ToLogical(int displayRow, int displayColumn, int rows, int columns, int quarterTurns)
    {
        (int shownRows, int shownColumns) = DisplaySize(rows, columns, quarterTurns);
        ValidateCell(displayRow, displayColumn, shownRows, shownColumns);
        return Normalize(quarterTurns) switch
        {
            1 => (rows - 1 - displayColumn, displayRow),
            2 => (rows - 1 - displayRow, columns - 1 - displayColumn),
            3 => (displayColumn, columns - 1 - displayRow),
            _ => (displayRow, displayColumn),
        };
    }

    private static void ValidateSize(int rows, int columns)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
    }

    private static void ValidateCell(int row, int column, int rows, int columns)
    {
        ValidateSize(rows, columns);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, rows);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, columns);
    }
}
