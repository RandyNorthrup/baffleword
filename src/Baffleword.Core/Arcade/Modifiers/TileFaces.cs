// <copyright file="TileFaces.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Random;

/// <summary>
/// Picks another face for a tile from its own die, as a bomb's blast and a wind gust turn tiles.
/// </summary>
public static class TileFaces
{
    /// <summary>
    /// Draws a face of the tile's die other than the one it shows, uniformly, with one draw from the stream.
    /// </summary>
    /// <param name="board">The board, whose dice the tile's die is one of.</param>
    /// <param name="tile">The tile.</param>
    /// <param name="random">The stream the draw comes from.</param>
    /// <returns>The face, or <see langword="null"/> when the die has no other face (no draw is made then).</returns>
    public static string? Other(ArcadeBoard board, ArcadeTile tile, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(tile);
        ArgumentNullException.ThrowIfNull(random);
        string[] others = [.. board.Dice[tile.Die].Faces.Where(face => face.Length > 0 && !string.Equals(face, tile.Face, StringComparison.Ordinal)).Distinct(StringComparer.Ordinal)];
        return others.Length == 0 ? null : others[random.NextInt(others.Length)];
    }

    /// <summary>
    /// Gets whether a tile is plain: no modifier, a letter of its own (not a wildcard or a blocked face).
    /// </summary>
    /// <param name="tile">The tile.</param>
    /// <returns>Whether it is plain.</returns>
    public static bool IsPlain(ArcadeTile tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        return tile.Modifier is null && tile.Face.Length > 0;
    }
}
