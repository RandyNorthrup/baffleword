// <copyright file="ArcadePresets.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;
using SkiaSharp;

/// <summary>
/// The arcade's particle presets, played by the arcade overlay layer beside its sprite sheets.
/// </summary>
public static class ArcadePresets
{
    // The leaf sheet's six greens (its frames 1 to 6; 7 to 9 are autumn leaves).
    private static readonly ImmutableArray<FxSheetSprite> _leafGreens = [.. Enumerable.Range(0, 6).Select(frame => new FxSheetSprite(frame))];

    /// <summary>
    /// Gets the coin sparkle: a few gold stars and glitter where coins leave a tile and where they land. Reduced motion and
    /// the Low tier scale its particles down as for every preset.
    /// </summary>
    public static FxEffectPreset CoinSparkle { get; } = new()
    {
        Id = FxPresetIds.CoinSparkle,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "coin-stars",
                Sprite = ParticleSprite.Star,
                Ramp = ClassicPalette.GoldGlitter,
                Count = 6,
                Speed = new FxRange(1.2f, 2.8f),
                Drag = 2.4f,
                Life = new FxRange(0.35f, 0.6f),
                StartSize = new FxRange(0.12f, 0.16f),
                EndSize = new FxRange(0.02f, 0.04f),
                RotationSpeed = new FxRange(-180f, 180f),
            },
            new FxEmitterSpec
            {
                Name = "coin-glitter",
                Sprite = ParticleSprite.Dot,
                Ramp = ClassicPalette.GoldSpark,
                Count = 10,
                Speed = new FxRange(0.6f, 2.2f),
                Gravity = 1.2f,
                Drag = 1.4f,
                Life = new FxRange(0.4f, 0.7f),
                StartSize = FxRange.Of(0.06f),
                EndSize = FxRange.Of(0.02f),
            },
        ],
    };

    /// <summary>
    /// Gets a boss's attack landing, on its attack sheet's impact frame: a 60 ms hit-stop and a shake over
    /// the board, no particles (the attack's own effect sheet plays). The game plays none of it under reduced motion, and
    /// the engine drops the shake and hit-stop there anyway.
    /// </summary>
    public static FxEffectPreset BossImpact { get; } = new()
    {
        Id = FxPresetIds.BossImpact,
        Shake = 0.45f,
        HitStop = new FxHitStopSpec(0.06f, 0.1f, 0.12f, 0f),
        Emitters = [],
    };

    /// <summary>
    /// Gets a bomb's blast, played with its <c>bomb_explosion</c> sheet (which carries the flash, the fireball and the
    /// smoke, so the scheduler sees one flash per blast): orange sparks thrown out, a shockwave ring, a hard shake and a
    /// short hit-stop. The game plays none of it under reduced motion, and the engine drops the shake and hit-stop there
    /// anyway.
    /// </summary>
    public static FxEffectPreset BombBlast { get; } = new()
    {
        Id = FxPresetIds.BombBlast,
        Shake = 0.55f,
        HitStop = new FxHitStopSpec(0.06f, 0.1f, 0.12f, 0f),
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "blast-sparks",
                Sprite = ParticleSprite.Streak,
                Shape = ParticleShape.Streak,
                Blend = ParticleBlend.Additive,
                Ramp = ClassicPalette.GoldSpark,
                Count = 14,
                IsRadial = true,
                Speed = new FxRange(3f, 6.5f),
                Drag = 3.2f,
                Gravity = 2.4f,
                Life = new FxRange(0.3f, 0.55f),
                StartSize = new FxRange(0.07f, 0.11f),
                EndSize = FxRange.Of(0.02f),
                Stretch = 0.05f,
            },
            new FxEmitterSpec
            {
                Name = "blast-shockwave",
                Sprite = ParticleSprite.Ring,
                Ramp = new ColorRamp(
                    new FxColorStop(0f, FxColors.Hex(0xFFE2B0).WithAlpha(200)),
                    new FxColorStop(1f, FxColors.Hex(0xFF9A4A).WithAlpha(0))),
                Count = 1,
                Life = FxRange.Of(0.28f),
                StartSize = FxRange.Of(0.4f),
                EndSize = FxRange.Of(1.6f),
                SizeEase = EaseKind.OutCubic,
            },
        ],
    };

    /// <summary>
    /// Gets the leaves a cut vine scatters: the leaf sheet's six greens thrown up off the tile, fluttering (a slow spin
    /// and a flip) as they fall and fade. Without the sheet they fall as small green flakes. Low keeps about 60% of them.
    /// </summary>
    public static FxEffectPreset VineLeaves { get; } = new()
    {
        Id = FxPresetIds.VineLeaves,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "vine-leaves",
                Sprite = ParticleSprite.Confetti,
                Shape = ParticleShape.Confetti,
                SheetSprites = _leafGreens,
                Ramp = LeafFade(),
                Count = 7,
                SpawnShape = FxSpawnShape.Area,
                Speed = new FxRange(0.9f, 1.8f),
                Direction = new FxRange(-150f, -30f),
                Gravity = 2.2f,
                Drag = 1.6f,
                Turbulence = 0.3f,
                Life = new FxRange(0.9f, 1.4f),
                StartSize = new FxRange(0.22f, 0.32f),
                EndSize = new FxRange(0.18f, 0.26f),
                Rotation = new FxRange(0f, 360f),
                RotationSpeed = new FxRange(-160f, 160f),
                FlipSpeed = new FxRange(4f, 9f),
            },
        ],
    };

    /// <summary>
    /// Gets the leaves a wind gust blows off a tile as it turns it: the leaf sheet's greens and its three autumn leaves,
    /// streaming left to right with a flutter. Low keeps about 60% of them.
    /// </summary>
    public static FxEffectPreset GustLeaves { get; } = new()
    {
        Id = FxPresetIds.GustLeaves,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "gust-leaves",
                Sprite = ParticleSprite.Confetti,
                Shape = ParticleShape.Confetti,
                SheetSprites = [.. Enumerable.Range(0, 9).Select(frame => new FxSheetSprite(frame))],
                Ramp = LeafFade(),
                Count = 3,
                SpawnShape = FxSpawnShape.Area,
                Speed = new FxRange(2.4f, 3.6f),
                Direction = new FxRange(-12f, 8f),
                Drag = 0.6f,
                Turbulence = 0.4f,
                Life = new FxRange(0.6f, 0.9f),
                StartSize = new FxRange(0.18f, 0.26f),
                EndSize = new FxRange(0.16f, 0.22f),
                Rotation = new FxRange(0f, 360f),
                RotationSpeed = new FxRange(-240f, 240f),
                FlipSpeed = new FxRange(5f, 10f),
            },
        ],
    };

    /// <summary>
    /// Creates a library holding every arcade preset.
    /// </summary>
    /// <returns>A new library.</returns>
    public static FxPresetLibrary CreateLibrary()
    {
        var library = new FxPresetLibrary();
        library.Register(CoinSparkle);
        library.Register(BombBlast);
        library.Register(BossImpact);
        library.Register(VineLeaves);
        library.Register(GustLeaves);
        return library;
    }

    // A leaf keeps its own colors (a white ramp), fading in at once and out over its last quarter.
    private static ColorRamp LeafFade() => new(
        new FxColorStop(0f, SKColors.White.WithAlpha(0)),
        new FxColorStop(0.05f, SKColors.White),
        new FxColorStop(0.75f, SKColors.White),
        new FxColorStop(1f, SKColors.White.WithAlpha(0)));
}
