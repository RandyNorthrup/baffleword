// <copyright file="WeatherLine.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The row or column a Wind Gust marks and turns.
/// </summary>
/// <param name="IsRow">Whether it is a row (else a column).</param>
/// <param name="Index">The row's or column's index, from 0.</param>
public sealed record WeatherLine(bool IsRow, int Index)
{
    /// <summary>
    /// Gets the squares of the line on a board, in the order the gust turns them (left to right, top to bottom).
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The squares.</returns>
    public IReadOnlyList<TilePosition> SquaresOn(ArcadeBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);
        return IsRow
            ? [.. Enumerable.Range(0, board.Columns).Select(column => new TilePosition(Index, column))]
            : [.. Enumerable.Range(0, board.Rows).Select(row => new TilePosition(row, Index))];
    }
}
