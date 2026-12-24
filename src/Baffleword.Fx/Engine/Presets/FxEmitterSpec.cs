// <copyright file="FxEmitterSpec.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;

/// <summary>
/// One particle layer of an effect, as data. Distances are in units of the target tile's edge length (so a preset
/// looks the same on every board size), times in seconds and angles in degrees (0 is right, -90 is up).
/// </summary>
public sealed record FxEmitterSpec
{
    /// <summary>Gets the layer name, used in diagnostics.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the atlas sprite.</summary>
    public ParticleSprite Sprite { get; init; } = ParticleSprite.Dot;

    /// <summary>
    /// Gets the scene sheet's sprites the particles are drawn from, one picked at random per particle, in the sheet's
    /// own colors; empty draws <see cref="Sprite"/>. Only an engine created with a particle sheet draws them.
    /// </summary>
    public ImmutableArray<FxSheetSprite> SheetSprites { get; init; } = [];

    /// <summary>Gets how many times a second a two-frame sheet sprite alternates its frames.</summary>
    public float AlternateRate { get; init; }

    /// <summary>Gets the quad orientation and deformation.</summary>
    public ParticleShape Shape { get; init; } = ParticleShape.Billboard;

    /// <summary>Gets the blend group.</summary>
    public ParticleBlend Blend { get; init; } = ParticleBlend.Alpha;

    /// <summary>Gets the color over life.</summary>
    public required ColorRamp Ramp { get; init; }

    /// <summary>Gets alternative ramps picked at random per particle (for example confetti colors).</summary>
    public ImmutableArray<ColorRamp> RampVariants { get; init; } = [];

    /// <summary>Gets the particle count at intensity 0, before quality and reduced-motion scaling.</summary>
    public int Count { get; init; } = 1;

    /// <summary>Gets the extra particles at intensity 1 (linear in between).</summary>
    public float CountPerIntensity { get; init; }

    /// <summary>Gets the intensity below which the layer does not fire.</summary>
    public float MinIntensity { get; init; }

    /// <summary>Gets which tiles the layer fires on.</summary>
    public FxEmitterTarget Target { get; init; } = FxEmitterTarget.EachTile;

    /// <summary>Gets where in the target particles start.</summary>
    public FxSpawnShape SpawnShape { get; init; } = FxSpawnShape.Point;

    /// <summary>Gets the inset of the spawn area, in units.</summary>
    public float SpawnInset { get; init; }

    /// <summary>Gets the lifetime range.</summary>
    public FxRange Life { get; init; } = FxRange.Of(0.5f);

    /// <summary>Gets the start delay range.</summary>
    public FxRange Delay { get; init; }

    /// <summary>Gets the extra delay per tile index, which staggers <see cref="FxEmitterTarget.EachTile"/> layers.</summary>
    public float DelayPerIndex { get; init; }

    /// <summary>Gets the speed range in units per second.</summary>
    public FxRange Speed { get; init; }

    /// <summary>Gets the speed multiplier added at intensity 1.</summary>
    public float SpeedPerIntensity { get; init; }

    /// <summary>
    /// Gets the direction range in degrees. When <see cref="IsRadial"/> is set it is a jitter added to the
    /// outward direction instead.
    /// </summary>
    public FxRange Direction { get; init; } = new(0f, 360f);

    /// <summary>Gets a value indicating whether particles fly away from the target center.</summary>
    public bool IsRadial { get; init; }

    /// <summary>Gets an extra upward speed in units per second.</summary>
    public float Lift { get; init; }

    /// <summary>Gets the start size range in units.</summary>
    public FxRange StartSize { get; init; } = FxRange.Of(0.1f);

    /// <summary>Gets the end size range in units.</summary>
    public FxRange EndSize { get; init; } = FxRange.Of(0.1f);

    /// <summary>Gets the curve from start size to end size.</summary>
    public EaseKind SizeEase { get; init; } = EaseKind.Linear;

    /// <summary>Gets the gravity in units per second squared (positive is down).</summary>
    public float Gravity { get; init; }

    /// <summary>Gets the linear drag per second.</summary>
    public float Drag { get; init; }

    /// <summary>Gets the initial rotation range in degrees.</summary>
    public FxRange Rotation { get; init; }

    /// <summary>Gets the rotation speed range in degrees per second.</summary>
    public FxRange RotationSpeed { get; init; }

    /// <summary>Gets the confetti tumble speed range in radians per second.</summary>
    public FxRange FlipSpeed { get; init; }

    /// <summary>Gets the streak lengthening per unit of speed (units per second).</summary>
    public float Stretch { get; init; }

    /// <summary>Gets the wander strength in units per second squared.</summary>
    public float Turbulence { get; init; }

    /// <summary>Gets a value indicating whether the layer is a flash, which reduced motion suppresses.</summary>
    public bool IsFlash { get; init; }

    /// <summary>
    /// Gets a value indicating whether the layer only plays on the High tier: large, fill-heavy decoration that a CPU
    /// raster canvas cannot afford.
    /// </summary>
    public bool RequiresHighTier { get; init; }
}
