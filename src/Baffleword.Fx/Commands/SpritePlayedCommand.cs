// <copyright file="SpritePlayedCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// A sprite sheet plays once over a tile, its art's tile on the tile (a used Gold tile's burst, a wildcard's reveal).
/// </summary>
/// <param name="Sheet">The sheet's name in the sprite library, such as <c>gold_burst</c>.</param>
/// <param name="Tile">The on-screen tile.</param>
/// <param name="Segment">A named segment of the sheet to play instead of every frame, or <see langword="null"/>.</param>
public sealed record SpritePlayedCommand(string Sheet, FxRect Tile, string? Segment) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.SpritePlayed;

    /// <summary>
    /// Gets where a swept sheet ends (the Torch's flame wall crossing the board): its art moves from <see cref="Tile"/>
    /// to here, evenly, over its clip; <see langword="null"/> for a sheet that stays on its tile.
    /// </summary>
    public FxRect? SweptTo { get; init; }
}
