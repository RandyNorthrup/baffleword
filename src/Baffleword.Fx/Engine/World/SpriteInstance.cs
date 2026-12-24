// <copyright file="SpriteInstance.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// One sprite sheet playing in the world: a one-shot over a tile, or a coin in flight along an arc. A one-shot can hold
/// coins to launch when its clip crosses its release frame. Plain data, so a pool of them never allocates.
/// </summary>
internal struct SpriteInstance
{
    /// <summary>The sheet's name in the sprite library.</summary>
    public string Sheet;

    /// <summary>When the sheet's clip shows which frame.</summary>
    public SpriteTimeline Timeline;

    /// <summary>The on-screen tile a one-shot covers, or the box a flying coin is drawn in at its start.</summary>
    public SKRect Tile;

    /// <summary>Where a swept sprite's art ends (<see cref="IsSweep"/>); its art moves there from <see cref="Tile"/>.</summary>
    public SKRect SweptTo;

    /// <summary>Whether the sprite's art moves across the board over its clip (the Torch's wall, the Shears' snip).</summary>
    public bool IsSweep;

    /// <summary>The world time the instance started.</summary>
    public double Start;

    /// <summary>The play time of the previous step, for marker crossings; negative before the first step.</summary>
    public double Previous;

    /// <summary>Whether this is a coin in flight rather than a one-shot over a tile.</summary>
    public bool IsFlight;

    /// <summary>A flight's start, or the point a one-shot's coins launch from.</summary>
    public SKPoint From;

    /// <summary>A flight's arc control point.</summary>
    public SKPoint Control;

    /// <summary>Where a flight (or a one-shot's coins) lands.</summary>
    public SKPoint Target;

    /// <summary>A flight's length in seconds.</summary>
    public double Duration;

    /// <summary>The tile edge a flying coin is sized from.</summary>
    public float Unit;

    /// <summary>
    /// How many tiles across a flying coin's art tile is drawn as it leaves (the released subject's scale); it shrinks
    /// toward the counter from there.
    /// </summary>
    public float Scale;

    /// <summary>
    /// How far into its clip a flying coin starts, in seconds, so its spin carries on from the frame it was released on.
    /// </summary>
    public double ClipOffset;

    /// <summary>How many coins a one-shot launches as its release frame ends; 0 for none.</summary>
    public int Launches;

    /// <summary>The sheet the launched coins fly as.</summary>
    public string? FlightSheet;

    /// <summary>The flying coins' clip.</summary>
    public SpriteTimeline? FlightTimeline;

    /// <summary>The sparkle played where coins launch and land; <see langword="null"/> for none.</summary>
    public FxEffectPreset? Sparkle;
}
