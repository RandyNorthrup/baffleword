// <copyright file="TitlePresets.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;
using SkiaSharp;

/// <summary>
/// The hints the title's easter-egg props play when clicked, one per Arcade world: a short, quiet burst of the world's
/// own particles (petals, snow, embers, spray...) from the prop. Sizes and speeds are in units of the prop's box (its
/// shorter side), so a hint looks the same at every window size. Each lasts about a second and a half, and every
/// particle fades out rather than vanishing. The colors are chosen to read on the warm wood of both table themes:
/// saturated where a pale one would wash out, with a soft glow behind a prop whose own colors match its particles.
/// </summary>
public static class TitlePresets
{
    /// <summary>Verdant Meadow: petals drift up from the flowers.</summary>
    public const string PetalsId = "title.petals";

    /// <summary>Glacier Peaks: snow flurries inside and around the globe.</summary>
    public const string SnowId = "title.snow";

    /// <summary>Ember Caldera: embers rise from the stone.</summary>
    public const string EmbersId = "title.embers";

    /// <summary>Storm Coast: sea spray around the bottle.</summary>
    public const string SprayId = "title.spray";

    /// <summary>Shifting Sands: the hourglass shines and golden glints fall through it.</summary>
    public const string SandId = "title.sand";

    /// <summary>Clockwork Foundry: brass sparks fly from the gears.</summary>
    public const string SparksId = "title.sparks";

    /// <summary>Arcane Library: blue runes rise from the book.</summary>
    public const string RunesId = "title.runes";

    /// <summary>Starfall Void: stars twinkle over the chart.</summary>
    public const string StarsId = "title.stars";

    /// <summary>Neon Arcade: neon pixels pop from the screen.</summary>
    public const string PixelsId = "title.pixels";

    /// <summary>Emerald Jungle: green fireflies drift up around the idol.</summary>
    public const string FirefliesId = "title.fireflies";

    /// <summary>Gets the meadow's petals: white, butter, lavender and blush petals that drift up and tumble.</summary>
    public static FxEffectPreset Petals { get; } = new()
    {
        Id = PetalsId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "meadow-petals",
                Sprite = ParticleSprite.Dot,
                Shape = ParticleShape.Confetti,
                Ramp = Fade(FxColors.Hex(0xFFFDF4), 0.95f),
                RampVariants = [Fade(FxColors.Hex(0xFFD84A), 0.95f), Fade(FxColors.Hex(0xA77BE0), 0.95f), Fade(FxColors.Hex(0xFFD6E2), 0.95f)],
                Count = 14,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.2f,
                Delay = new FxRange(0f, 0.25f),
                Direction = new FxRange(-130f, -50f),
                Speed = new FxRange(0.35f, 0.8f),
                Gravity = -0.05f,
                Drag = 1.2f,
                Turbulence = 0.6f,
                Life = new FxRange(1.1f, 1.6f),
                StartSize = new FxRange(0.08f, 0.11f),
                EndSize = new FxRange(0.07f, 0.1f),
                Rotation = new FxRange(0f, 360f),
                RotationSpeed = new FxRange(-220f, 220f),
                FlipSpeed = new FxRange(3f, 7f),
            },
        ],
    };

    /// <summary>Gets the globe's snow: white flakes swirl up, then settle slowly.</summary>
    public static FxEffectPreset Snow { get; } = new()
    {
        Id = SnowId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "glacier-snow",
                Sprite = ParticleSprite.Dot,
                Ramp = Fade(SKColors.White, 0.95f),
                Count = 22,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.22f,
                Delay = new FxRange(0f, 0.2f),
                Direction = new FxRange(-160f, -20f),
                Speed = new FxRange(0.15f, 0.55f),
                Gravity = 0.35f,
                Drag = 2.2f,
                Turbulence = 0.5f,
                Life = new FxRange(1.0f, 1.6f),
                StartSize = new FxRange(0.04f, 0.06f),
                EndSize = new FxRange(0.03f, 0.05f),
            },
        ],
    };

    /// <summary>Gets the stone's embers: hot orange sparks rise and cool, with a warm glow.</summary>
    public static FxEffectPreset Embers { get; } = new()
    {
        Id = EmbersId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "ember-sparks",
                Sprite = ParticleSprite.Streak,
                Shape = ParticleShape.Streak,
                Blend = ParticleBlend.Additive,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, FxColors.Hex(0xFFFFF2C0)),
                    new FxColorStop(0.2f, FxColors.Hex(0xFFFFB347)),
                    new FxColorStop(0.65f, FxColors.Hex(0xCCFF6A1A)),
                    new FxColorStop(1f, Clear(0xB83A0A))),
                Count = 16,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.3f,
                Delay = new FxRange(0f, 0.35f),
                Direction = new FxRange(-115f, -65f),
                Speed = new FxRange(0.6f, 1.3f),
                Gravity = -0.2f,
                Drag = 1.4f,
                Turbulence = 0.7f,
                Life = new FxRange(0.7f, 1.2f),
                StartSize = new FxRange(0.035f, 0.05f),
                EndSize = FxRange.Of(0.012f),
                Stretch = 0.035f,
            },
            Shine("ember-glow", 0xFF8A2A, 0xFF5A10, 0x66),
        ],
    };

    /// <summary>Gets the coast's spray: sea-blue droplets and foam bubbles burst up and fall back.</summary>
    public static FxEffectPreset Spray { get; } = new()
    {
        Id = SprayId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "storm-spray",
                Sprite = ParticleSprite.Dot,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, Clear(0xFFFFFF)),
                    new FxColorStop(0.1f, FxColors.Hex(0xF2FFFFFF)),
                    new FxColorStop(0.55f, FxColors.Hex(0xE65FB4E8)),
                    new FxColorStop(1f, Clear(0x2E86C8))),
                Count = 22,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.25f,
                Delay = new FxRange(0f, 0.2f),
                Direction = new FxRange(-150f, -30f),
                Speed = new FxRange(0.7f, 1.4f),
                Gravity = 2.2f,
                Drag = 1.0f,
                Life = new FxRange(0.6f, 1.0f),
                StartSize = new FxRange(0.045f, 0.065f),
                EndSize = new FxRange(0.03f, 0.045f),
            },
            new FxEmitterSpec
            {
                Name = "storm-bubbles",
                Sprite = ParticleSprite.Ring,
                Ramp = Fade(FxColors.Hex(0xFFFFFF), 0.9f),
                Count = 7,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.3f,
                Delay = new FxRange(0.05f, 0.4f),
                Direction = new FxRange(-100f, -80f),
                Speed = new FxRange(0.15f, 0.35f),
                Turbulence = 0.4f,
                Life = new FxRange(0.8f, 1.3f),
                StartSize = new FxRange(0.08f, 0.11f),
                EndSize = new FxRange(0.11f, 0.14f),
            },
        ],
    };

    /// <summary>Gets the hourglass's sand: a warm shine, and bright gold glints that fall softly through the glass.</summary>
    public static FxEffectPreset Sand { get; } = new()
    {
        Id = SandId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "sands-glints",
                Sprite = ParticleSprite.Star,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, Clear(0xFFFFFF)),
                    new FxColorStop(0.15f, FxColors.Hex(0xFFFFFFFF)),
                    new FxColorStop(0.6f, FxColors.Hex(0xE6FFE6A0)),
                    new FxColorStop(1f, Clear(0xF2C462))),
                Count = 16,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.2f,
                Delay = new FxRange(0f, 0.5f),
                Direction = new FxRange(80f, 100f),
                Speed = new FxRange(0.05f, 0.2f),
                Gravity = 0.3f,
                Drag = 1.5f,
                Life = new FxRange(0.7f, 1.1f),
                StartSize = new FxRange(0.12f, 0.16f),
                EndSize = FxRange.Of(0.04f),
                RotationSpeed = new FxRange(-90f, 90f),
            },
            Shine("sands-shine", 0xFFE7A0, 0xFFC860, 0x70),
        ],
    };

    /// <summary>Gets the foundry's sparks: hot orange sparks and brass glints fly out from the gears.</summary>
    public static FxEffectPreset Sparks { get; } = new()
    {
        Id = SparksId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "clockwork-sparks",
                Sprite = ParticleSprite.Streak,
                Shape = ParticleShape.Streak,
                Blend = ParticleBlend.Additive,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, FxColors.Hex(0xFFFFF6D0)),
                    new FxColorStop(0.15f, FxColors.Hex(0xFFFFB347)),
                    new FxColorStop(0.6f, FxColors.Hex(0xE6FF7A1A)),
                    new FxColorStop(1f, Clear(0xC0440A))),
                Count = 16,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.3f,
                Delay = new FxRange(0f, 0.3f),
                Direction = new FxRange(-160f, -20f),
                Speed = new FxRange(0.9f, 1.6f),
                Gravity = 2.0f,
                Drag = 1.4f,
                Life = new FxRange(0.5f, 0.85f),
                StartSize = new FxRange(0.035f, 0.05f),
                EndSize = FxRange.Of(0.012f),
                Stretch = 0.035f,
            },
            new FxEmitterSpec
            {
                Name = "clockwork-glints",
                Sprite = ParticleSprite.Star,
                Ramp = Fade(SKColors.White, 0.95f),
                Count = 5,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.2f,
                Delay = new FxRange(0.1f, 0.6f),
                Life = new FxRange(0.5f, 0.8f),
                StartSize = new FxRange(0.14f, 0.18f),
                EndSize = FxRange.Of(0.05f),
                RotationSpeed = new FxRange(-60f, 60f),
            },
        ],
    };

    /// <summary>Gets the library's runes: blue glints and motes rise from the book like loosed spell marks, in a blue glow.</summary>
    public static FxEffectPreset Runes { get; } = new()
    {
        Id = RunesId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "arcane-runes",
                Sprite = ParticleSprite.Star,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, Clear(0xCFEAFF)),
                    new FxColorStop(0.2f, FxColors.Hex(0xFFCFEAFF)),
                    new FxColorStop(0.6f, FxColors.Hex(0xF04F8FFF)),
                    new FxColorStop(1f, Clear(0x2A5CD9))),
                Count = 12,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.25f,
                Delay = new FxRange(0f, 0.45f),
                Direction = new FxRange(-110f, -70f),
                Speed = new FxRange(0.25f, 0.55f),
                Drag = 1.2f,
                Turbulence = 0.5f,
                Life = new FxRange(0.9f, 1.3f),
                StartSize = new FxRange(0.12f, 0.16f),
                EndSize = FxRange.Of(0.05f),
                RotationSpeed = new FxRange(-120f, 120f),
            },
            new FxEmitterSpec
            {
                Name = "arcane-motes",
                Sprite = ParticleSprite.Dot,
                Ramp = Fade(FxColors.Hex(0x4F9BFF), 0.9f),
                Count = 10,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.3f,
                Delay = new FxRange(0f, 0.4f),
                Direction = new FxRange(-120f, -60f),
                Speed = new FxRange(0.2f, 0.5f),
                Turbulence = 0.6f,
                Life = new FxRange(0.8f, 1.3f),
                StartSize = new FxRange(0.045f, 0.06f),
                EndSize = FxRange.Of(0.02f),
            },
            Shine("arcane-glow", 0x4FA8FF, 0x2A5CD9, 0x70),
        ],
    };

    /// <summary>Gets the void's stars: pale gold and white stars twinkle on over the chart and fade.</summary>
    public static FxEffectPreset Stars { get; } = new()
    {
        Id = StarsId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "starfall-stars",
                Sprite = ParticleSprite.Star,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, Clear(0xFFFFFF)),
                    new FxColorStop(0.25f, FxColors.Hex(0xFFFFFBE8)),
                    new FxColorStop(0.7f, FxColors.Hex(0xCCFFE29A)),
                    new FxColorStop(1f, Clear(0xFFD06A))),
                Count = 9,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.05f,
                Delay = new FxRange(0f, 0.7f),
                Speed = new FxRange(0f, 0.05f),
                Life = new FxRange(0.6f, 1.0f),
                StartSize = new FxRange(0.07f, 0.1f),
                EndSize = new FxRange(0.12f, 0.16f),
                SizeEase = EaseKind.OutBack,
                RotationSpeed = new FxRange(-45f, 45f),
            },
            new FxEmitterSpec
            {
                Name = "starfall-streak",
                Sprite = ParticleSprite.Streak,
                Shape = ParticleShape.Streak,
                Ramp = Fade(FxColors.Hex(0xFFF6D8), 0.9f),
                Count = 1,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.1f,
                Delay = FxRange.Of(0.25f),
                Direction = new FxRange(150f, 160f),
                Speed = FxRange.Of(1.4f),
                Life = FxRange.Of(0.55f),
                StartSize = FxRange.Of(0.05f),
                EndSize = FxRange.Of(0.02f),
                Stretch = 0.09f,
            },
        ],
    };

    /// <summary>Gets the arcade's pixels: little magenta, cyan and gold squares pop out of the screen and fall.</summary>
    public static FxEffectPreset Pixels { get; } = new()
    {
        Id = PixelsId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "neon-pixels",
                Sprite = ParticleSprite.Confetti,
                Ramp = Fade(FxColors.Hex(0xFF4FD8), 0.95f),
                RampVariants = [Fade(FxColors.Hex(0x4FF2FF), 0.95f), Fade(FxColors.Hex(0xFFD84F), 0.95f), Fade(FxColors.Hex(0xB06BFF), 0.95f)],
                Count = 16,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.3f,
                Delay = new FxRange(0f, 0.15f),
                Direction = new FxRange(-150f, -30f),
                Speed = new FxRange(0.8f, 1.5f),
                Gravity = 2.8f,
                Drag = 1.0f,
                Life = new FxRange(0.7f, 1.1f),
                StartSize = new FxRange(0.045f, 0.06f),
                EndSize = new FxRange(0.045f, 0.06f),
            },
        ],
    };

    /// <summary>Gets the jungle's fireflies: pale yellow lights that blink and wander up around the idol, in a green glow.</summary>
    public static FxEffectPreset Fireflies { get; } = new()
    {
        Id = FirefliesId,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "jungle-fireflies",
                Sprite = ParticleSprite.Star,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, Clear(0xFFF9C4)),
                    new FxColorStop(0.2f, FxColors.Hex(0xFFFFF9C4)),
                    new FxColorStop(0.45f, FxColors.Hex(0xA0D8FF5A)),
                    new FxColorStop(0.7f, FxColors.Hex(0xFFFFF9C4)),
                    new FxColorStop(1f, Clear(0xB8F040))),
                Count = 10,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.1f,
                Delay = new FxRange(0f, 0.4f),
                Direction = new FxRange(-140f, -40f),
                Speed = new FxRange(0.15f, 0.35f),
                Turbulence = 0.8f,
                Life = new FxRange(1.1f, 1.6f),
                StartSize = new FxRange(0.2f, 0.26f),
                EndSize = new FxRange(0.16f, 0.2f),
                RotationSpeed = new FxRange(-40f, 40f),
            },
            Shine("jungle-glow", 0x8CFF5A, 0x3CC03C, 0x60),
        ],
    };

    /// <summary>Gets every title preset.</summary>
    public static ImmutableArray<FxEffectPreset> All { get; } = [Petals, Snow, Embers, Spray, Sand, Sparks, Runes, Stars, Pixels, Fireflies];

    /// <summary>Gets the ids of every title preset.</summary>
    public static ImmutableArray<string> Ids { get; } = [.. All.Select(preset => preset.Id)];

    /// <summary>
    /// Creates a library holding every title preset.
    /// </summary>
    /// <returns>A new library.</returns>
    public static FxPresetLibrary CreateLibrary()
    {
        var library = new FxPresetLibrary();
        foreach (FxEffectPreset preset in All)
        {
            library.Register(preset);
        }

        return library;
    }

    // A color fully transparent (FxColors.Hex reads 0x00RRGGBB as opaque RGB, so a clear stop names its alpha).
    private static SKColor Clear(uint rgb) => FxColors.Hex(rgb).WithAlpha(0);

    // A color that fades in quickly, holds and fades out.
    private static ColorRamp Fade(SKColor color, float peak)
    {
        byte alpha = (byte)MathF.Round(255f * peak);
        return new ColorRamp(
            new FxColorStop(0f, color.WithAlpha(0)),
            new FxColorStop(0.12f, color.WithAlpha(alpha)),
            new FxColorStop(0.7f, color.WithAlpha(alpha)),
            new FxColorStop(1f, color.WithAlpha(0)));
    }

    // A soft glow behind the prop that swells and fades once, in the world's color.
    private static FxEmitterSpec Shine(string name, uint color, uint fadeTo, byte peak) => new()
    {
        Name = name,
        Sprite = ParticleSprite.Glow,
        Blend = ParticleBlend.Additive,
        Ramp = new ColorRamp(
            new FxColorStop(0f, Clear(color)),
            new FxColorStop(0.3f, FxColors.Hex(color).WithAlpha(peak)),
            new FxColorStop(1f, Clear(fadeTo))),
        Count = 1,
        Life = FxRange.Of(0.9f),
        StartSize = FxRange.Of(0.7f),
        EndSize = FxRange.Of(1.0f),
        SizeEase = EaseKind.OutCubic,
        IsFlash = true,
    };
}
