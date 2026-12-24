// <copyright file="TileMove.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A tile that fell down its column in a cascade, keeping its letter and modifier.
/// </summary>
/// <param name="TileId">The tile's id.</param>
/// <param name="From">The square it was on.</param>
/// <param name="To">The square it fell to, below <paramref name="From"/>.</param>
public sealed record TileMove(int TileId, TilePosition From, TilePosition To)
{
    /// <summary>Gets how many rows the tile fell.</summary>
    public int Rows => To.Row - From.Row;
}
