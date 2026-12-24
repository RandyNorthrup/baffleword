// <copyright file="WeatherPresets.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;

/// <summary>
/// The Arcade weather's particles, each a steady ambience over the board while its event plays:
/// Golden Hour's warm motes, a Blizzard's snow, an Eruption's embers and ash, a Thunderstorm's rain and a Flood's
/// lighter rain. They fall in the layer between the tiles' faces and their letters, faint and fine, so the letters keep
/// their contrast through them; the Low tier
/// keeps about 60% of them (<see cref="FxRenderPolicy.LowTierParticleFraction"/>) and reduced motion none, as for every
/// ambience. A Wind Gust has no particles of its own: its streaks are a sheet across its line.
/// </summary>
public static class WeatherPresets
{
    /// <summary>The id of Golden Hour's motes.</summary>
    public const string GoldenHourId = "weather.golden-hour";

    /// <summary>The id of a Blizzard's snow.</summary>
    public const string BlizzardId = "weather.blizzard";

    /// <summary>The id of an Eruption's embers and ash.</summary>
    public const string EruptionId = "weather.eruption";

    /// <summary>The id of a Thunderstorm's rain.</summary>
    public const string ThunderstormId = "weather.thunderstorm";

    /// <summary>The id of a Flood's rain.</summary>
    public const string FloodId = "weather.flood";

    /// <summary>Gets Golden Hour's motes: warm glints drifting up through the low sun.</summary>
    public static FxEffectPreset GoldenHour { get; } = new()
    {
        Id = GoldenHourId,
        Ambient = new FxAmbientSpec
        {
            RatePerMegapixel = 40f,
            PrewarmSeconds = 2f,
            Particles = new FxEmitterSpec
            {
                Name = "golden-hour-motes",
                Sprite = ParticleSprite.Twinkle,
                Ramp = Fade(FxColors.Hex(0xFFD27A), peak: 0.55f),
                SpawnShape = FxSpawnShape.Area,
                Life = new FxRange(2.5f, 4f),
                Speed = new FxRange(0.02f, 0.05f),
                Direction = new FxRange(-120f, -60f),
                Turbulence = 0.02f,
                StartSize = new FxRange(0.01f, 0.018f),
                EndSize = new FxRange(0.004f, 0.008f),
                RotationSpeed = new FxRange(-30f, 30f),
            },
        },
    };

    /// <summary>Gets a Blizzard's snow: small flakes blown down and across.</summary>
    public static FxEffectPreset Blizzard { get; } = new()
    {
        Id = BlizzardId,
        Ambient = new FxAmbientSpec
        {
            RatePerMegapixel = 100f,
            PrewarmSeconds = 2f,
            Particles = new FxEmitterSpec
            {
                Name = "blizzard-snow",
                Sprite = ParticleSprite.Dot,
                Ramp = Fade(FxColors.Hex(0xF4FAFF), peak: 0.45f),
                SpawnShape = FxSpawnShape.Area,
                Life = new FxRange(1.8f, 3f),
                Speed = new FxRange(0.18f, 0.32f),
                Direction = new FxRange(55f, 80f),
                Turbulence = 0.06f,
                StartSize = new FxRange(0.005f, 0.009f),
                EndSize = new FxRange(0.003f, 0.007f),
            },
        },
    };

    /// <summary>Gets an Eruption's embers: sparks rising off the board, with falling ash among them.</summary>
    public static FxEffectPreset Eruption { get; } = new()
    {
        Id = EruptionId,
        Ambient = new FxAmbientSpec
        {
            RatePerMegapixel = 90f,
            PrewarmSeconds = 1.5f,
            Particles = new FxEmitterSpec
            {
                Name = "eruption-embers",
                Sprite = ParticleSprite.Glow,
                Blend = ParticleBlend.Additive,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, FxColors.Hex(0xFFB347).WithAlpha(0)),
                    new FxColorStop(0.2f, FxColors.Hex(0xFF8A2A).WithAlpha(150)),
                    new FxColorStop(0.7f, FxColors.Hex(0xE8462A).WithAlpha(110)),
                    new FxColorStop(1f, FxColors.Hex(0x5A2A20).WithAlpha(0))),
                SpawnShape = FxSpawnShape.Area,
                Life = new FxRange(1.2f, 2.2f),
                Speed = new FxRange(0.08f, 0.2f),
                Direction = new FxRange(-115f, -65f),
                Turbulence = 0.05f,
                StartSize = new FxRange(0.008f, 0.014f),
                EndSize = new FxRange(0.003f, 0.006f),
            },
        },
    };

    /// <summary>Gets a Thunderstorm's rain: fast, thin, slanting streaks.</summary>
    public static FxEffectPreset Thunderstorm { get; } = new()
    {
        Id = ThunderstormId,
        Ambient = new FxAmbientSpec
        {
            RatePerMegapixel = 420f,
            PrewarmSeconds = 1f,
            Particles = Rain("thunderstorm-rain", peak: 0.32f),
        },
    };

    /// <summary>Gets a Flood's rain: the storm's streaks, lighter.</summary>
    public static FxEffectPreset Flood { get; } = new()
    {
        Id = FloodId,
        Ambient = new FxAmbientSpec
        {
            RatePerMegapixel = 220f,
            PrewarmSeconds = 1f,
            Particles = Rain("flood-rain", peak: 0.26f),
        },
    };

    /// <summary>Gets every weather preset.</summary>
    public static ImmutableArray<FxEffectPreset> All { get; } = [
        GoldenHour, Blizzard, Eruption, Thunderstorm, Flood,
        Climate("weather.earthquake", GoldenHour, 0xAE926F, 32),
        Climate("weather.tornado", Blizzard, 0xACCBC5, 45),
        Climate("weather.heatwave", Eruption, 0xF7B660, 23),
        Climate("weather.aurora", GoldenHour, 0x89E8D1, 36),
        Climate("weather.rainbow", GoldenHour, 0xE8B7FE, 35),
    ];

    private static FxEffectPreset Climate(string id, FxEffectPreset original, uint color, float density)
    {
        FxAmbientSpec ambient = original.Ambient!;
        return original with
        {
            Id = id,
            Ambient = ambient with
            {
                RatePerMegapixel = density,
                Particles = ambient.Particles with { Name = id, Ramp = Fade(FxColors.Hex(color), 0.54f) },
            },
        };
    }

    private static FxEmitterSpec Rain(string name, float peak) => new()
    {
        Name = name,
        Sprite = ParticleSprite.Streak,
        Shape = ParticleShape.Streak,
        Ramp = Fade(FxColors.Hex(0xCFE3F5), peak),
        SpawnShape = FxSpawnShape.Area,
        Life = new FxRange(0.35f, 0.55f),
        Speed = new FxRange(1.5f, 2.1f),
        Direction = new FxRange(98f, 106f),
        StartSize = new FxRange(0.005f, 0.008f),
        EndSize = new FxRange(0.004f, 0.006f),
        Stretch = 0.008f,
    };

    private static ColorRamp Fade(SkiaSharp.SKColor color, float peak)
    {
        byte alpha = (byte)MathF.Round(255f * peak);
        return new ColorRamp(
            new FxColorStop(0f, color.WithAlpha(0)),
            new FxColorStop(0.2f, color.WithAlpha(alpha)),
            new FxColorStop(0.8f, color.WithAlpha(alpha)),
            new FxColorStop(1f, color.WithAlpha(0)));
    }
}
