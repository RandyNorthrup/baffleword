// <copyright file="FxEmitter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Turns an <see cref="FxEmitterSpec"/> into particles. Every random draw comes from the world's seeded generator
/// in a fixed order, so the same inputs always produce the same particles. Allocation-free.
/// </summary>
internal static class FxEmitter
{
    private const float DegreesToRadians = MathF.PI / 180f;
    private const float MinLife = 0.01f;

    /// <summary>
    /// Emits one layer onto a target, scaled by intensity and the world's render policy.
    /// </summary>
    /// <param name="world">The world receiving the particles.</param>
    /// <param name="spec">The layer.</param>
    /// <param name="area">The target rectangle.</param>
    /// <param name="intensity">The effect intensity in [0, 1].</param>
    /// <param name="index">The target's position in the word, used for stagger.</param>
    public static void Emit(FxWorld world, FxEmitterSpec spec, SKRect area, float intensity, int index)
    {
        FxRenderPolicy policy = world.Policy;
        if (intensity < spec.MinIntensity || (spec.IsFlash && !policy.AllowsFlash)
            || (spec.RequiresHighTier && policy.Quality != FxQuality.High))
        {
            return;
        }

        int count = policy.ScaleCount(spec.Count + (spec.CountPerIntensity * intensity));
        var spawn = new SpawnArgs(area, UnitOf(area), 1f + (spec.SpeedPerIntensity * intensity), index * spec.DelayPerIndex);
        for (int i = 0; i < count; i++)
        {
            SpawnOne(world, spec, in spawn);
        }

        if (spec.IsFlash)
        {
            world.CountFlashParticles(count);
        }
    }

    /// <summary>
    /// Emits exactly one particle of a layer, for continuous emitters whose rate is already scaled.
    /// </summary>
    /// <param name="world">The world receiving the particle.</param>
    /// <param name="spec">The layer.</param>
    /// <param name="area">The target rectangle.</param>
    public static void EmitOne(FxWorld world, FxEmitterSpec spec, SKRect area)
    {
        var spawn = new SpawnArgs(area, UnitOf(area), 1f, 0f);
        SpawnOne(world, spec, in spawn);
    }

    /// <summary>
    /// Returns the tile unit of a target: its shorter edge.
    /// </summary>
    /// <param name="area">The target rectangle.</param>
    /// <returns>The unit length in device-independent pixels, at least 1.</returns>
    public static float UnitOf(SKRect area) => Math.Max(1f, Math.Min(area.Width, area.Height));

    private static void SpawnOne(FxWorld world, FxEmitterSpec spec, in SpawnArgs args)
    {
        FxRandom random = world.Random;
        float unit = args.Unit;
        SKPoint origin = SpawnPoint(spec, args.Area, unit, random);
        float angle = Direction(spec, args.Area, origin, random);
        float speed = spec.Speed.Sample(random) * unit * args.SpeedScale;

        ref Particle p = ref world.Particles.Spawn();
        p.X = origin.X;
        p.Y = origin.Y;
        p.VelocityX = MathF.Cos(angle) * speed;
        p.VelocityY = (MathF.Sin(angle) * speed) - (spec.Lift * unit);
        p.Life = Math.Max(MinLife, spec.Life.Sample(random));
        p.Age = -(spec.Delay.Sample(random) + args.BaseDelay);
        p.StartSize = spec.StartSize.Sample(random) * unit;
        p.EndSize = spec.EndSize.Sample(random) * unit;
        p.SizeEase = world.Policy.AdjustEase(spec.SizeEase);
        p.Gravity = spec.Gravity * unit;
        p.Drag = spec.Drag;
        p.Turbulence = spec.Turbulence * unit;
        p.Rotation = spec.Rotation.Sample(random) * DegreesToRadians;
        p.RotationSpeed = spec.RotationSpeed.Sample(random) * DegreesToRadians;
        p.Flip = random.Angle();
        p.FlipSpeed = spec.FlipSpeed.Sample(random);
        p.Stretch = spec.Stretch / unit;
        p.Seed = random.Range(0f, 100f);
        p.Ramp = spec.RampVariants.IsDefaultOrEmpty ? spec.Ramp : spec.RampVariants[random.NextIndex(spec.RampVariants.Length)];
        p.Sprite = spec.Sprite;
        p.Shape = spec.Shape;
        p.Blend = spec.Blend;
        p.IsFlash = spec.IsFlash;
        if (!spec.SheetSprites.IsDefaultOrEmpty)
        {
            // Drawn last, and only for sheet layers, so every other preset keeps its sequence of random draws.
            FxSheetSprite sprite = spec.SheetSprites[random.NextIndex(spec.SheetSprites.Length)];
            p.SheetFrame = (short)(sprite.Frame + 1);
            p.SheetAlternate = (short)(sprite.Alternate + 1);
            p.AlternateRate = spec.AlternateRate;
        }
    }

    private static SKPoint SpawnPoint(FxEmitterSpec spec, SKRect area, float unit, FxRandom random)
    {
        float inset = Math.Min(spec.SpawnInset * unit, Math.Min(area.Width, area.Height) / 2f);
        return spec.SpawnShape switch
        {
            FxSpawnShape.Area => new SKPoint(
                random.Range(area.Left + inset, area.Right - inset),
                random.Range(area.Top + inset, area.Bottom - inset)),
            FxSpawnShape.Outline => OutlinePoint(area, random.NextUnit()),
            _ => new SKPoint(area.MidX, area.MidY),
        };
    }

    private static SKPoint OutlinePoint(SKRect area, float t)
    {
        float width = area.Width;
        float height = area.Height;
        float distance = t * 2f * (width + height);
        if (distance < width)
        {
            return new SKPoint(area.Left + distance, area.Top);
        }

        distance -= width;
        if (distance < height)
        {
            return new SKPoint(area.Right, area.Top + distance);
        }

        distance -= height;
        if (distance < width)
        {
            return new SKPoint(area.Right - distance, area.Bottom);
        }

        return new SKPoint(area.Left, area.Bottom - (distance - width));
    }

    private static float Direction(FxEmitterSpec spec, SKRect area, SKPoint origin, FxRandom random)
    {
        float sampled = spec.Direction.Sample(random) * DegreesToRadians;
        if (!spec.IsRadial)
        {
            return sampled;
        }

        float dx = origin.X - area.MidX;
        float dy = origin.Y - area.MidY;
        bool atCenter = (dx * dx) + (dy * dy) < 1e-6f;
        float outward = atCenter ? random.Angle() : MathF.Atan2(dy, dx);
        return outward + sampled;
    }

    private readonly record struct SpawnArgs(SKRect Area, float Unit, float SpeedScale, float BaseDelay);
}
