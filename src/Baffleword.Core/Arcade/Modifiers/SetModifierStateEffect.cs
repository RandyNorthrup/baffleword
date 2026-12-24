// <copyright file="SetModifierStateEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Replaces the state of the modifier on the tile at a square; ignored when that tile has no modifier.
/// </summary>
/// <param name="Position">The square.</param>
/// <param name="State">The new state.</param>
public sealed record SetModifierStateEffect(TilePosition Position, ModifierState State) : ModifierEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
