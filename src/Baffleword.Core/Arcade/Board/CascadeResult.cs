// <copyright file="CascadeResult.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What one cascade did to the board, for the screen to animate: the tiles that burst, the tiles that fell, and the new
/// tiles that dropped in from above.
/// </summary>
/// <param name="Burst">The tiles taken off, in the order the word used them.</param>
/// <param name="Moves">The tiles that fell, column by column from the left, top to bottom.</param>
/// <param name="Drops">The new tiles, in reading order of the squares they landed on.</param>
/// <param name="HealthRerolls">How many times the new tiles were rolled again because the board held too few words.</param>
public sealed record CascadeResult(
    IReadOnlyList<TileBurst> Burst,
    IReadOnlyList<TileMove> Moves,
    IReadOnlyList<TileDrop> Drops,
    int HealthRerolls)
{
    /// <summary>Gets the result of no cascade.</summary>
    public static CascadeResult None { get; } = new([], [], [], 0);
}
