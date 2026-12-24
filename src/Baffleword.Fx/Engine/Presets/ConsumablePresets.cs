// <copyright file="ConsumablePresets.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// The Arcade consumables' and the trick tiles' particle presets: Slow-mo's time
/// ripple, Clock Freeze's frost, +15 s's clock burst, Shake's dice tumble, Swap's sparks and a Fading tile's wisps. Each
/// plays once over the rectangle it is given (the clock, a tile) on the arcade's overlay layer; the game screen plays
/// none under reduced motion, where the HUD's feedback carries the moment, and Low keeps about 60% of their particles.
/// </summary>
public static class ConsumablePresets
{
    /// <summary>Gets Slow-mo's time ripple: three slow, gray-blue rings spreading from the clock, one after another.</summary>
    public static FxEffectPreset TimeRipple { get; } = new()
    {
        Id = FxPresetIds.TimeRipple,
        Emitters =
        [
            Ring("time-ripple-1", 0xB8C6D8, 0f, 1.1f),
            Ring("time-ripple-2", 0x9FB2C9, 0.18f, 1.1f),
            Ring("time-ripple-3", 0x8A9EB6, 0.36f, 1.1f),
        ],
    };

    /// <summary>Gets Clock Freeze's frost: ice-white shards bursting over the clock and a cold ring, as the crust forms.</summary>
    public static FxEffectPreset FrostCrust { get; } = new()
    {
        Id = FxPresetIds.FrostCrust,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "frost-shards",
                Sprite = ParticleSprite.Twinkle,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, FxColors.Hex(0xF4FBFF)),
                    new FxColorStop(1f, FxColors.Hex(0xA8D8F0).WithAlpha(0))),
                Count = 12,
                IsRadial = true,
                Speed = new FxRange(0.8f, 1.8f),
                Drag = 3f,
                Life = new FxRange(0.45f, 0.75f),
                StartSize = new FxRange(0.12f, 0.2f),
                EndSize = FxRange.Of(0.04f),
                Rotation = new FxRange(0f, 360f),
            },
            Ring("frost-ring", 0xCDEBFA, 0f, 0.5f),
        ],
    };

    /// <summary>Gets +15 s's clock burst: gold sparks thrown from the clock.</summary>
    public static FxEffectPreset ClockBurst { get; } = new()
    {
        Id = FxPresetIds.ClockBurst,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "clock-burst",
                Sprite = ParticleSprite.Star,
                Blend = ParticleBlend.Additive,
                Ramp = ClassicPalette.GoldSpark,
                Count = 10,
                IsRadial = true,
                Speed = new FxRange(1.4f, 2.6f),
                Drag = 2.6f,
                Gravity = 0.6f,
                Life = new FxRange(0.4f, 0.65f),
                StartSize = new FxRange(0.1f, 0.16f),
                EndSize = FxRange.Of(0.03f),
            },
        ],
    };

    /// <summary>Gets Shake's dice tumble: small dice-white chips tossed up off a rolled tile, tumbling as they fall.</summary>
    public static FxEffectPreset DiceTumble { get; } = new()
    {
        Id = FxPresetIds.DiceTumble,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "dice-chips",
                Sprite = ParticleSprite.Confetti,
                Shape = ParticleShape.Confetti,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, FxColors.Hex(0xFFFDF6)),
                    new FxColorStop(0.7f, FxColors.Hex(0xF1E7D2)),
                    new FxColorStop(1f, FxColors.Hex(0xE6D8BC).WithAlpha(0))),
                Count = 3,
                SpawnShape = FxSpawnShape.Area,
                Speed = new FxRange(0.8f, 1.5f),
                Direction = new FxRange(-140f, -40f),
                Gravity = 3f,
                Drag = 1.2f,
                Life = new FxRange(0.45f, 0.7f),
                StartSize = new FxRange(0.1f, 0.14f),
                EndSize = new FxRange(0.08f, 0.12f),
                Rotation = new FxRange(0f, 360f),
                RotationSpeed = new FxRange(-420f, 420f),
                FlipSpeed = new FxRange(6f, 12f),
            },
        ],
    };

    /// <summary>Gets Swap's sparks: a spray thrown up from a tile as it trades places with the other.</summary>
    public static FxEffectPreset SwapSparks { get; } = new()
    {
        Id = FxPresetIds.SwapSparks,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "swap-sparks",
                Sprite = ParticleSprite.Streak,
                Shape = ParticleShape.Streak,
                Blend = ParticleBlend.Additive,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, FxColors.Hex(0xE8F4FF)),
                    new FxColorStop(1f, FxColors.Hex(0x7FB8FF).WithAlpha(0))),
                Count = 8,
                Speed = new FxRange(1.6f, 3f),
                Direction = new FxRange(-160f, -20f),
                Drag = 2.8f,
                Gravity = 1.2f,
                Life = new FxRange(0.3f, 0.5f),
                StartSize = new FxRange(0.06f, 0.09f),
                EndSize = FxRange.Of(0.02f),
                Stretch = 0.04f,
            },
        ],
    };

    /// <summary>Gets a Fading tile's wisps: pale wisps rising off it and thinning out as its letter fades.</summary>
    public static FxEffectPreset FadeWisps { get; } = new()
    {
        Id = FxPresetIds.FadeWisps,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "fade-wisps",
                Sprite = ParticleSprite.Glow,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, SKColors.White.WithAlpha(0)),
                    new FxColorStop(0.2f, FxColors.Hex(0xE9E4F5).WithAlpha(150)),
                    new FxColorStop(1f, FxColors.Hex(0xC9C0E0).WithAlpha(0))),
                Count = 6,
                SpawnShape = FxSpawnShape.Area,
                Speed = new FxRange(0.25f, 0.5f),
                Direction = new FxRange(-110f, -70f),
                Turbulence = 0.4f,
                Life = new FxRange(0.7f, 1.1f),
                StartSize = new FxRange(0.18f, 0.26f),
                EndSize = new FxRange(0.32f, 0.44f),
            },
        ],
    };

    /// <summary>Gets every preset here, in warm-up order.</summary>
    public static IReadOnlyList<FxEffectPreset> All { get; } = [TimeRipple, FrostCrust, ClockBurst, DiceTumble, SwapSparks, FadeWisps];

    // One ring spreading from the center of the target and fading, starting a little after the effect does.
    private static FxEmitterSpec Ring(string name, uint colour, float delay, float life) => new()
    {
        Name = name,
        Sprite = ParticleSprite.Ring,
        Ramp = new ColorRamp(
            new FxColorStop(0f, FxColors.Hex(colour).WithAlpha(190)),
            new FxColorStop(1f, FxColors.Hex(colour).WithAlpha(0))),
        Count = 1,
        Delay = FxRange.Of(delay),
        Life = FxRange.Of(life),
        StartSize = FxRange.Of(0.5f),
        EndSize = FxRange.Of(2.4f),
        SizeEase = EaseKind.OutCubic,
    };
}
