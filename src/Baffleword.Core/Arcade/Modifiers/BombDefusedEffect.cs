// <copyright file="BombDefusedEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A bomb was used in a valid word before its fuse ran out, defusing it.
/// </summary>
/// <param name="Position">The bomb's square.</param>
/// <param name="CloseCall">Whether its fuse had less than <see cref="TileTuning.BombCloseCall"/> left.</param>
public sealed record BombDefusedEffect(TilePosition Position, bool CloseCall) : ModifierEventEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
