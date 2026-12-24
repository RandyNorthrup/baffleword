// <copyright file="CycleTilesEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Moves each tile to the next square of a closed path, carrying its face and modifier with it.</summary>
/// <param name="Squares">Distinct positions in movement order.</param>
public sealed record CycleTilesEffect(IReadOnlyList<TilePosition> Squares) : ModifierEffect
{
    /// <summary>Selects a row from left to right.</summary>
    /// <param name="board">The board.</param>
    /// <param name="row">Row to move.</param>
    /// <returns>The cycle.</returns>
    internal static CycleTilesEffect Row(ArcadeBoard board, int row) => new([.. board.Positions.Where(p => p.Row == row)]);

    /// <summary>Selects a column from top to bottom.</summary>
    /// <param name="board">The board.</param>
    /// <param name="column">Column to move.</param>
    /// <returns>The cycle.</returns>
    internal static CycleTilesEffect Column(ArcadeBoard board, int column) => new([.. board.Positions.Where(p => p.Column == column)]);

    /// <summary>Selects a clockwise two by two block.</summary>
    /// <param name="board">The board.</param>
    /// <param name="near">A square in the block.</param>
    /// <returns>The cycle.</returns>
    internal static CycleTilesEffect Gear(ArcadeBoard board, TilePosition near)
    {
        int row = Math.Min(near.Row, board.Rows - 2);
        int column = Math.Min(near.Column, board.Columns - 2);
        return new CycleTilesEffect([new(row, column), new(row, column + 1), new(row + 1, column + 1), new(row + 1, column)]);
    }

    /// <summary>Selects the outside ring clockwise.</summary>
    /// <param name="board">The board.</param>
    /// <returns>The cycle.</returns>
    internal static CycleTilesEffect Rim(ArcadeBoard board)
    {
        List<TilePosition> squares = [.. board.Positions.Where(p => p.Row == 0)];
        squares.AddRange(board.Positions.Where(p => p.Column == board.Columns - 1 && p.Row > 0));
        squares.AddRange(board.Positions.Where(p => p.Row == board.Rows - 1 && p.Column < board.Columns - 1).Reverse());
        squares.AddRange(board.Positions.Where(p => p.Column == 0 && p.Row > 0 && p.Row < board.Rows - 1).Reverse());
        return new CycleTilesEffect(squares);
    }
}
