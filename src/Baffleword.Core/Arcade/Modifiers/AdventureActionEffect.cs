// <copyright file="AdventureActionEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>A collectible opening, hatching, splitting or striking a particular space.</summary>
/// <param name="Position">Location of the action.</param>
/// <param name="Id">The tile that acted.</param>
public sealed record AdventureActionEffect(TilePosition Position, string Id) : ModifierEventEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
