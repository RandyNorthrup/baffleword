// <copyright file="TileSelectedCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// A tile joined the selection path: plays the tile-select pop.
/// </summary>
/// <param name="Tile">The selected tile in effects-layer coordinates.</param>
public sealed record TileSelectedCommand(FxRect Tile) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.TileSelected;
}
