// <copyright file="FxEmitterTarget.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Which of an effect's tiles an emitter fires on.
/// </summary>
public enum FxEmitterTarget
{
    /// <summary>Once per tile, staggered by the tile's position in the word.</summary>
    EachTile,

    /// <summary>Once, on the last tile (the end of the word).</summary>
    LastTile,

    /// <summary>Once, on the bounding box of all tiles.</summary>
    Group,
}
