// <copyright file="PlaceModifierEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Puts a modifier on the tile at a square that has none (a square that already has one keeps it), starting from the
/// modifier's <see cref="TileModifier.InitialState"/>.
/// </summary>
/// <param name="Position">The square.</param>
/// <param name="ModifierId">The modifier, by its id in the session's <see cref="ModifierCatalog"/>.</param>
public sealed record PlaceModifierEffect(TilePosition Position, string ModifierId) : ModifierEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
