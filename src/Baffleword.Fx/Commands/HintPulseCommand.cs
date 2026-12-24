// <copyright file="HintPulseCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// A hint points at a tile: plays the hint glow pulse together with the tile-select pop.
/// </summary>
/// <param name="Tile">The hinted tile in effects-layer coordinates.</param>
public sealed record HintPulseCommand(FxRect Tile) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.HintPulse;
}
