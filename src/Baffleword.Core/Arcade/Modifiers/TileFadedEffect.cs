// <copyright file="TileFadedEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A fading tile's letter faded to "?" on screen; it still counts as its letter.
/// </summary>
/// <param name="Position">The tile's square.</param>
public sealed record TileFadedEffect(TilePosition Position) : ModifierEventEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
