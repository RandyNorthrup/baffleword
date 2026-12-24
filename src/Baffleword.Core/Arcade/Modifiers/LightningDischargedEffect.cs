// <copyright file="LightningDischargedEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A lightning tile left unused discharged, stunning its plain neighbors.
/// </summary>
/// <param name="Position">The lightning tile's square.</param>
public sealed record LightningDischargedEffect(TilePosition Position) : ModifierEventEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
