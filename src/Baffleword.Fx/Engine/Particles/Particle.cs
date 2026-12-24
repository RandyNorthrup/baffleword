// <copyright file="Particle.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// One particle, stored by value in a pooled array: no per-particle allocation and swap-remove on death.
/// Positions are in device-independent pixels, times in seconds, angles in radians.
/// </summary>
internal struct Particle
{
    /// <summary>Horizontal position.</summary>
    public float X;

    /// <summary>Vertical position.</summary>
    public float Y;

    /// <summary>Horizontal velocity per second.</summary>
    public float VelocityX;

    /// <summary>Vertical velocity per second (positive is down).</summary>
    public float VelocityY;

    /// <summary>Seconds lived; negative while waiting out a spawn delay.</summary>
    public float Age;

    /// <summary>Total lifetime in seconds.</summary>
    public float Life;

    /// <summary>Rotation in radians.</summary>
    public float Rotation;

    /// <summary>Rotation speed in radians per second.</summary>
    public float RotationSpeed;

    /// <summary>Size (quad height) at birth.</summary>
    public float StartSize;

    /// <summary>Size (quad height) at death.</summary>
    public float EndSize;

    /// <summary>Linear drag per second.</summary>
    public float Drag;

    /// <summary>Downward acceleration per second squared.</summary>
    public float Gravity;

    /// <summary>Streak lengthening per unit of speed.</summary>
    public float Stretch;

    /// <summary>Confetti tumble phase in radians.</summary>
    public float Flip;

    /// <summary>Confetti tumble speed in radians per second.</summary>
    public float FlipSpeed;

    /// <summary>Wander acceleration strength.</summary>
    public float Turbulence;

    /// <summary>Per-particle phase offset for turbulence.</summary>
    public float Seed;

    /// <summary>Color and alpha over life.</summary>
    public ColorRamp Ramp;

    /// <summary>Atlas sprite.</summary>
    public ParticleSprite Sprite;

    /// <summary>The scene sheet's frame drawn, counted from 1; 0 draws <see cref="Sprite"/> instead.</summary>
    public short SheetFrame;

    /// <summary>The sheet frame it alternates with, counted from 1; 0 for none.</summary>
    public short SheetAlternate;

    /// <summary>How many times a second the two sheet frames alternate.</summary>
    public float AlternateRate;

    /// <summary>Quad orientation and deformation.</summary>
    public ParticleShape Shape;

    /// <summary>Blend group.</summary>
    public ParticleBlend Blend;

    /// <summary>Curve from start size to end size.</summary>
    public EaseKind SizeEase;

    /// <summary>Whether the particle belongs to a flash layer.</summary>
    public bool IsFlash;
}
