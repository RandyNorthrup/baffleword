// <copyright file="TilePosition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Globalization;

/// <summary>
/// A square of an arcade board, by row and column from the top-left corner. Tiles move between squares when a cascade
/// drops them; the square itself never moves.
/// </summary>
/// <param name="Row">The row, 0 at the top.</param>
/// <param name="Column">The column, 0 on the left.</param>
public readonly record struct TilePosition(int Row, int Column)
{
    /// <summary>
    /// Gets a value indicating whether this square touches <paramref name="other"/>, diagonals included. A square never
    /// touches itself.
    /// </summary>
    /// <param name="other">The other square.</param>
    /// <returns><see langword="true"/> when the two squares are neighbors.</returns>
    public bool IsAdjacentTo(TilePosition other) =>
        this != other && Math.Abs(Row - other.Row) <= 1 && Math.Abs(Column - other.Column) <= 1;

    /// <summary>
    /// Gets the square's row-major index on a board with <paramref name="columns"/> columns.
    /// </summary>
    /// <param name="columns">The board's columns.</param>
    /// <returns>The index, 0 for the top-left square.</returns>
    public int IndexOn(int columns) => (Row * columns) + Column;

    /// <inheritdoc/>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"({Row}, {Column})");
}
