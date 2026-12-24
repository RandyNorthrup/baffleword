// <copyright file="SpriteAnchor.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The pixel of a frame placed on the target point (for example the tile center).
/// </summary>
/// <param name="X">The horizontal pixel within the frame.</param>
/// <param name="Y">The vertical pixel within the frame.</param>
/// <param name="Kind">A description of what the anchor marks, such as "tile_center".</param>
public sealed record SpriteAnchor(float X, float Y, string? Kind);
