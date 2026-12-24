// <copyright file="FxOverlaySpec.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// The procedural overlay of an effect, as data. Distances are in units of the target tile's edge length.
/// </summary>
public sealed record FxOverlaySpec
{
    /// <summary>Gets an overlay that draws nothing.</summary>
    public static FxOverlaySpec None { get; } = new();

    /// <summary>Gets the overlay type.</summary>
    public FxOverlayKind Kind { get; init; }

    /// <summary>Gets the duration in seconds.</summary>
    public float Duration { get; init; } = 0.4f;

    /// <summary>Gets the main color (outline, glow or text fill).</summary>
    public SKColor Color { get; init; } = SKColors.White;

    /// <summary>Gets the accent color (shimmer band or secondary fill).</summary>
    public SKColor AccentColor { get; init; } = SKColors.White;

    /// <summary>Gets the flash color; flashes are suppressed under reduced motion.</summary>
    public SKColor FlashColor { get; init; } = SKColors.White;

    /// <summary>Gets the motion amplitude in units: ring growth, wiggle distance or rise height.</summary>
    public float Amplitude { get; init; }

    /// <summary>Gets the oscillation frequency in hertz, for wiggles.</summary>
    public float Frequency { get; init; }

    /// <summary>Gets the delay between consecutive tiles in seconds.</summary>
    public float Stagger { get; init; }

    /// <summary>Gets the main motion curve; overshooting curves are flattened under reduced motion.</summary>
    public EaseKind Curve { get; init; } = EaseKind.OutCubic;
}
