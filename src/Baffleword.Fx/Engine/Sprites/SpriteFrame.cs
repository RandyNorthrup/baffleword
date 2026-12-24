// <copyright file="SpriteFrame.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The frame of a clip to draw at a moment: <paramref name="Frame"/>, and during a crossfade, <paramref name="Next"/>
/// drawn over it at <paramref name="Blend"/> opacity while <paramref name="Frame"/> fades by as much.
/// </summary>
/// <param name="Frame">The zero-based frame.</param>
/// <param name="Next">The zero-based frame fading in; <paramref name="Frame"/> when there is no crossfade.</param>
/// <param name="Blend">How far the crossfade has gone, from 0 (only <paramref name="Frame"/>) to 1.</param>
public readonly record struct SpriteFrame(int Frame, int Next, float Blend)
{
    /// <summary>Gets a value indicating whether two frames are drawn (a crossfade under way).</summary>
    public bool IsBlending => Next != Frame && Blend > 0f;

    /// <summary>
    /// Gets a single frame, with no crossfade.
    /// </summary>
    /// <param name="frame">The zero-based frame.</param>
    /// <returns>The frame.</returns>
    public static SpriteFrame Of(int frame) => new(frame, frame, 0f);
}
