// <copyright file="SheetAmbient.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;

/// <summary>
/// Builds a scene's ambient layers from its particle sheet: each layer draws some of the sheet's frames, in their own
/// colors, and moves them by one of the tuned <see cref="FxParticleMotion"/>s. Like every ambient preset they are
/// quiet: small, slow and fading in and out, so they never compete with the board. Sizes and speeds are in units of
/// the layer region's shorter edge, so a scene looks the same at every window size.
/// </summary>
public static class SheetAmbient
{
    /// <summary>The largest rate a layer may ask for, in particles per second per megapixel.</summary>
    public const float MaxRate = 40f;

    /// <summary>The largest particle size a layer may ask for, as a share of its region's shorter edge.</summary>
    public const float MaxSize = 0.2f;

    // Seconds simulated when a scene opens, so its slowest particles are already spread over it.
    private const float PrewarmSeconds = 10f;

    // How far a layer's own angle may wander, either way, in degrees.
    private const float AngleJitter = 6f;

    /// <summary>
    /// Builds one ambient layer.
    /// </summary>
    /// <param name="name">The layer's name, for diagnostics.</param>
    /// <param name="motion">How the particles move.</param>
    /// <param name="sprites">The sheet frames drawn (one picked at random per particle); at least one.</param>
    /// <param name="rate">Particles per second per megapixel of the region, before the quality tier thins them.</param>
    /// <param name="size">The particle size range, as shares of the region's shorter edge.</param>
    /// <param name="region">The region particles start in, as fractions of the scene.</param>
    /// <param name="angle">The direction of travel in degrees (0 is right, 90 is down), or <see langword="null"/> for the motion's own.</param>
    /// <returns>The layer.</returns>
    /// <exception cref="ArgumentException">No sprite, or a rate or size out of range.</exception>
    public static FxAmbientSpec Layer(
        string name,
        FxParticleMotion motion,
        ImmutableArray<FxSheetSprite> sprites,
        float rate,
        FxRange size,
        FxRect region,
        float? angle = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (sprites.IsDefaultOrEmpty)
        {
            throw new ArgumentException("A sheet layer draws at least one frame.", nameof(sprites));
        }

        if (rate <= 0f || rate > MaxRate)
        {
            throw new ArgumentOutOfRangeException(nameof(rate), rate, $"A sheet layer's rate is above 0 and at most {MaxRate}.");
        }

        if (size.Min <= 0f || size.Max < size.Min || size.Max > MaxSize)
        {
            throw new ArgumentOutOfRangeException(nameof(size), $"A sheet layer's sizes run from above 0 to at most {MaxSize}.");
        }

        FxEmitterSpec particles = Motion(motion, name, size) with { SheetSprites = sprites, SpawnShape = FxSpawnShape.Area };
        if (angle is { } heading)
        {
            particles = particles with { Direction = new FxRange(heading - AngleJitter, heading + AngleJitter) };
        }

        return new FxAmbientSpec
        {
            Particles = particles,
            RatePerMegapixel = rate,
            Region = region,
            PrewarmSeconds = PrewarmSeconds,
        };
    }

    private static FxEmitterSpec Motion(FxParticleMotion motion, string name, FxRange size) => motion switch
    {
        FxParticleMotion.Fall => new FxEmitterSpec
        {
            Name = name,
            Ramp = Fade(0.2f, 0.8f, 0.95f),
            Life = new FxRange(9f, 14f),
            Speed = new FxRange(0.03f, 0.06f),
            Direction = new FxRange(75f, 105f),
            Turbulence = 0.03f,
            StartSize = size,
            EndSize = size,
            Rotation = new FxRange(0f, 360f),
            RotationSpeed = new FxRange(-70f, 70f),
            AlternateRate = 2f,
        },
        FxParticleMotion.Rise => new FxEmitterSpec
        {
            Name = name,
            Ramp = Fade(0.15f, 0.7f, 0.9f),
            Life = new FxRange(6f, 10f),
            Speed = new FxRange(0.025f, 0.05f),
            Direction = new FxRange(-100f, -80f),
            Turbulence = 0.02f,
            StartSize = size,
            EndSize = new FxRange(size.Min * 0.7f, size.Max * 0.7f),
            Rotation = new FxRange(-20f, 20f),
            RotationSpeed = new FxRange(-30f, 30f),
            AlternateRate = 3f,
        },
        FxParticleMotion.Drift => new FxEmitterSpec
        {
            Name = name,
            Ramp = Fade(0.25f, 0.75f, 0.85f),
            Life = new FxRange(6f, 10f),
            Speed = new FxRange(0.004f, 0.012f),
            Direction = new FxRange(0f, 360f),
            Turbulence = 0.01f,
            StartSize = size,
            EndSize = size,
            RotationSpeed = new FxRange(-10f, 10f),
            AlternateRate = 1.5f,
        },
        FxParticleMotion.Flutter => new FxEmitterSpec
        {
            Name = name,
            Ramp = Fade(0.1f, 0.85f, 1f),
            Life = new FxRange(8f, 12f),
            Speed = new FxRange(0.03f, 0.06f),
            Direction = new FxRange(-150f, -30f),
            Turbulence = 0.06f,
            StartSize = size,
            EndSize = size,
            AlternateRate = 6f,
        },
        FxParticleMotion.Twinkle => new FxEmitterSpec
        {
            Name = name,
            Ramp = Fade(0.3f, 0.6f, 0.95f),
            Life = new FxRange(2f, 4f),
            Speed = new FxRange(0f, 0.003f),
            Direction = new FxRange(0f, 360f),
            StartSize = size,
            EndSize = new FxRange(size.Min * 0.6f, size.Max * 0.6f),
            RotationSpeed = new FxRange(-20f, 20f),
            AlternateRate = 2f,
        },
        FxParticleMotion.Rain => new FxEmitterSpec
        {
            Name = name,
            Ramp = Fade(0.1f, 0.8f, 0.75f),
            Life = new FxRange(1.2f, 1.8f),
            Speed = new FxRange(0.6f, 0.9f),
            Direction = new FxRange(97f, 103f),
            StartSize = size,
            EndSize = size,
            AlternateRate = 4f,
        },
        FxParticleMotion.Shoot => new FxEmitterSpec
        {
            Name = name,
            Ramp = Fade(0.1f, 0.6f, 0.95f),
            Life = new FxRange(1f, 1.6f),
            Speed = new FxRange(0.5f, 0.8f),
            Direction = new FxRange(150f, 160f),
            StartSize = size,
            EndSize = new FxRange(size.Min * 0.8f, size.Max * 0.8f),
            AlternateRate = 4f,
        },
        _ => throw new ArgumentOutOfRangeException(nameof(motion), motion, "Not a particle motion."),
    };

    // White keeps the sheet's own colors; only the opacity fades in and out over the particle's life.
    private static ColorRamp Fade(float fullFrom, float fullUntil, float peak)
    {
        byte alpha = (byte)MathF.Round(255f * peak);
        return new ColorRamp(
            new FxColorStop(0f, SkiaSharp.SKColors.White.WithAlpha(0)),
            new FxColorStop(fullFrom, SkiaSharp.SKColors.White.WithAlpha(alpha)),
            new FxColorStop(fullUntil, SkiaSharp.SKColors.White.WithAlpha(alpha)),
            new FxColorStop(1f, SkiaSharp.SKColors.White.WithAlpha(0)));
    }
}
