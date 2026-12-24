// <copyright file="ClearedTiles.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The tiles a consumable cleared of one modifier at once (<see cref="ArcadeSession.ClearModifiers"/>), for the screen
/// to animate and the achievements to count.
/// </summary>
/// <param name="Squares">The squares cleared, in reading order.</param>
/// <param name="Charges">The charges they held together: the layers of ice melted.</param>
public sealed record ClearedTiles(IReadOnlyList<TilePosition> Squares, int Charges)
{
    /// <summary>Gets a clear that found nothing.</summary>
    public static ClearedTiles None { get; } = new([], 0);

    /// <summary>Gets a value indicating whether nothing was cleared.</summary>
    public bool IsEmpty => Squares.Count == 0;
}
