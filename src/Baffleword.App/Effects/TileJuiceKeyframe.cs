// <copyright file="TileJuiceKeyframe.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

/// <summary>
/// One keyframe of a tile's motion, applied through the tile's scale and translate transforms.
/// </summary>
/// <param name="Cue">The keyframe time as a fraction of the motion's duration, from 0 to 1.</param>
/// <param name="ScaleX">The horizontal scale (1 is the resting size).</param>
/// <param name="ScaleY">The vertical scale (1 is the resting size).</param>
/// <param name="OffsetX">The horizontal offset in device-independent pixels (0 is the resting position).</param>
public readonly record struct TileJuiceKeyframe(double Cue, double ScaleX, double ScaleY, double OffsetX);
