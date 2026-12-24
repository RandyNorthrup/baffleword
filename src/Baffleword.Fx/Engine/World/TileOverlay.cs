// <copyright file="TileOverlay.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// One running procedural overlay on a tile or point. The policy flags are captured when it starts and cleared
/// if reduced motion turns on while it runs.
/// </summary>
internal struct TileOverlay
{
    /// <summary>The overlay type.</summary>
    public FxOverlayKind Kind;

    /// <summary>The tile (or the square around the point).</summary>
    public SKRect Rect;

    /// <summary>The tile unit in device-independent pixels.</summary>
    public float Unit;

    /// <summary>The world time at which it starts (after stagger).</summary>
    public double Start;

    /// <summary>The duration in seconds.</summary>
    public float Duration;

    /// <summary>The main color.</summary>
    public SKColor Color;

    /// <summary>The accent color.</summary>
    public SKColor Accent;

    /// <summary>The flash color.</summary>
    public SKColor FlashColor;

    /// <summary>The motion amplitude in device-independent pixels.</summary>
    public float Amplitude;

    /// <summary>The oscillation frequency in hertz.</summary>
    public float Frequency;

    /// <summary>The main motion curve, already adjusted for the policy.</summary>
    public EaseKind Curve;

    /// <summary>Whether flashes may be drawn.</summary>
    public bool AllowsFlash;

    /// <summary>Whether it may move (wiggle).</summary>
    public bool AllowsMotion;

    /// <summary>Whether moving highlights (shimmer) may run.</summary>
    public bool AllowsSweep;
}
