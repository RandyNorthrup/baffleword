// <copyright file="ClassicPresets.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// The restrained classic-game presets. Sizes are in tile units, so they scale with the board.
/// </summary>
public static class ClassicPresets
{
    /// <summary>
    /// The delay between one revealed tile's ring and the next in <see cref="CipherReveal"/>, in seconds; the board's
    /// tile motion uses the same stagger, so each tile turns as its ring pops.
    /// </summary>
    public const float RevealStagger = 0.06f;

    /// <summary>Gets the tile-select pop: a blue ring pops out of the tile with a few sparks.</summary>
    public static FxEffectPreset TileSelect { get; } = new()
    {
        Id = FxPresetIds.TileSelect,
        Overlay = new FxOverlaySpec
        {
            Kind = FxOverlayKind.SelectPop,
            Duration = 0.32f,
            Color = ClassicPalette.BlueLight,
            AccentColor = ClassicPalette.Blue,
            FlashColor = SKColors.White,
            Amplitude = 0.22f,
            Curve = EaseKind.OutBack,
        },
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "select-sparks",
                Sprite = ParticleSprite.Twinkle,
                Ramp = ClassicPalette.SelectSpark,
                Count = 6,
                SpawnShape = FxSpawnShape.Outline,
                IsRadial = true,
                Direction = new FxRange(-20f, 20f),
                Speed = new FxRange(0.6f, 1.4f),
                Drag = 3f,
                Life = new FxRange(0.35f, 0.55f),
                StartSize = new FxRange(0.14f, 0.2f),
                EndSize = FxRange.Of(0.02f),
                SizeEase = EaseKind.OutCubic,
                RotationSpeed = new FxRange(-120f, 120f),
            },
        ],
    };

    /// <summary>
    /// Gets the selection-path trail: a wide glowing ribbon with a glowing node on every traced tile, a brighter head
    /// with sparkle motes, and light pulses running along it. A look may recolour it (<see cref="FxTrailColors"/>).
    /// </summary>
    public static FxEffectPreset PathTrail { get; } = new()
    {
        Id = FxPresetIds.PathTrail,
        Trail = new FxTrailSpec
        {
            OutlineColor = FxColors.WithOpacity(ClassicPalette.Navy, 0.6f),
            GlowColor = FxColors.WithOpacity(ClassicPalette.BlueLight, 0.4f),
            BodyColor = ClassicPalette.BluePale,
            CoreColor = SKColors.White,
            AcceptColor = ClassicPalette.Gold,
            RejectColor = ClassicPalette.Red,
            OutlineWidth = 0.46f,
            GlowWidth = 0.9f,
            BodyWidth = 0.3f,
            CoreWidth = 0.11f,
            NodeRadius = 0.16f,
            HeadEmitter = new FxEmitterSpec
            {
                Name = "trail-motes",
                Sprite = ParticleSprite.Dot,
                Ramp = ClassicPalette.TrailMote,
                Speed = new FxRange(0.2f, 0.6f),
                Lift = 0.3f,
                Drag = 2.5f,
                Life = new FxRange(0.3f, 0.5f),
                StartSize = new FxRange(0.08f, 0.12f),
                EndSize = FxRange.Of(0f),
            },
            HeadEmitRate = 30f,
        },
    };

    /// <summary>
    /// Gets the valid-word burst: gold sparks and stars on every tile, a warm flash, and confetti from the last
    /// tile whose amount grows with word length. Seven-letter words add a short hit-stop.
    /// </summary>
    public static FxEffectPreset WordBurst { get; } = new()
    {
        Id = FxPresetIds.WordBurst,
        Overlay = new FxOverlaySpec
        {
            Kind = FxOverlayKind.AcceptFlash,
            Duration = 0.45f,
            Color = ClassicPalette.Green,
            AccentColor = ClassicPalette.Gold,
            FlashColor = ClassicPalette.GoldPale,
            Amplitude = 0.05f,
            Stagger = 0.035f,
            Curve = EaseKind.OutBack,
        },
        Shake = 0f,
        ShakePerIntensity = 0.45f,
        HitStop = new FxHitStopSpec(0.05f, 0.15f, 0.12f, 0.8f),
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "burst-sparks",
                Sprite = ParticleSprite.Streak,
                Shape = ParticleShape.Streak,
                Ramp = ClassicPalette.GoldSpark,
                Count = 7,
                CountPerIntensity = 5f,
                DelayPerIndex = 0.035f,
                Speed = new FxRange(2.5f, 5.5f),
                SpeedPerIntensity = 0.3f,
                Drag = 3.5f,
                Gravity = 3f,
                Life = new FxRange(0.35f, 0.6f),
                StartSize = new FxRange(0.08f, 0.12f),
                EndSize = FxRange.Of(0.03f),
                Stretch = 0.06f,
            },
            new FxEmitterSpec
            {
                Name = "burst-stars",
                Sprite = ParticleSprite.Star,
                Ramp = ClassicPalette.GoldGlitter,
                Count = 2,
                CountPerIntensity = 2f,
                DelayPerIndex = 0.035f,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.15f,
                Speed = new FxRange(0.3f, 1.2f),
                Lift = 0.4f,
                Drag = 2f,
                Life = new FxRange(0.45f, 0.75f),
                StartSize = new FxRange(0.1f, 0.14f),
                EndSize = new FxRange(0.3f, 0.42f),
                SizeEase = EaseKind.OutBack,
                RotationSpeed = new FxRange(-90f, 90f),
            },
            new FxEmitterSpec
            {
                Name = "burst-flash",
                Sprite = ParticleSprite.Glow,
                Blend = ParticleBlend.Additive,
                Ramp = ClassicPalette.WarmFlash,
                Count = 1,
                DelayPerIndex = 0.035f,
                Life = FxRange.Of(0.24f),
                StartSize = FxRange.Of(1f),
                EndSize = FxRange.Of(1.8f),
                SizeEase = EaseKind.OutCubic,
                IsFlash = true,
                RequiresHighTier = true,
            },
            new FxEmitterSpec
            {
                Name = "burst-confetti",
                Sprite = ParticleSprite.Confetti,
                Shape = ParticleShape.Confetti,
                Ramp = ClassicPalette.Confetti[0],
                RampVariants = [.. ClassicPalette.Confetti],
                Target = FxEmitterTarget.LastTile,
                MinIntensity = 0.2f,
                Count = 6,
                CountPerIntensity = 22f,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.15f,
                Delay = new FxRange(0.02f, 0.08f),
                Direction = new FxRange(-150f, -30f),
                Speed = new FxRange(3f, 7f),
                Gravity = 9f,
                Drag = 1.8f,
                Turbulence = 1.5f,
                Life = new FxRange(1.1f, 1.7f),
                StartSize = new FxRange(0.13f, 0.18f),
                EndSize = new FxRange(0.13f, 0.18f),
                Rotation = new FxRange(0f, 360f),
                RotationSpeed = new FxRange(-400f, 400f),
                FlipSpeed = new FxRange(7f, 18f),
            },
        ],
    };

    /// <summary>Gets the invalid-word shake: tiles shake their heads in red, with a little dust and screen shake.</summary>
    public static FxEffectPreset InvalidShake { get; } = new()
    {
        Id = FxPresetIds.InvalidShake,
        Overlay = new FxOverlaySpec
        {
            Kind = FxOverlayKind.RejectWiggle,
            Duration = 0.42f,
            Color = ClassicPalette.Red,
            FlashColor = ClassicPalette.Red,
            Amplitude = 0.07f,
            Frequency = 9f,
        },
        Shake = 0.45f,
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "reject-dust",
                Sprite = ParticleSprite.Dot,
                Ramp = ClassicPalette.RejectDust,
                Count = 4,
                SpawnShape = FxSpawnShape.Area,
                SpawnInset = 0.2f,
                Speed = new FxRange(0.3f, 0.8f),
                Gravity = 2f,
                Life = new FxRange(0.3f, 0.45f),
                StartSize = FxRange.Of(0.09f),
                EndSize = FxRange.Of(0.03f),
            },
        ],
    };

    /// <summary>Gets the floating score label: overshoot scale-in, squash and stretch, rise and fade.</summary>
    public static FxEffectPreset ScoreFloat { get; } = new()
    {
        Id = FxPresetIds.ScoreFloat,
        Overlay = new FxOverlaySpec
        {
            Kind = FxOverlayKind.ScoreText,
            Duration = 0.95f,
            Color = ClassicPalette.Gold,
            AccentColor = ClassicPalette.Slate,
            Amplitude = 0.75f,
            Curve = EaseKind.OutBack,
        },
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "score-twinkles",
                Sprite = ParticleSprite.Twinkle,
                Ramp = ClassicPalette.GoldGlitter,
                Count = 4,
                Speed = new FxRange(0.5f, 1.4f),
                Drag = 2.5f,
                Life = new FxRange(0.3f, 0.5f),
                StartSize = new FxRange(0.14f, 0.2f),
                EndSize = FxRange.Of(0.02f),
                RotationSpeed = new FxRange(-90f, 90f),
            },
        ],
    };

    /// <summary>Gets the achievement sparkle: gold glow, shimmer disc, ring, stars and glitter.</summary>
    public static FxEffectPreset AchievementSparkle { get; } = new()
    {
        Id = FxPresetIds.AchievementSparkle,
        Overlay = new FxOverlaySpec
        {
            Kind = FxOverlayKind.AchievementGlow,
            Duration = 0.9f,
            Color = ClassicPalette.Gold,
            AccentColor = ClassicPalette.GoldPale,
            Amplitude = 0.9f,
        },
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "achievement-ring",
                Sprite = ParticleSprite.Ring,
                Ramp = ClassicPalette.GoldRing,
                Count = 1,
                Life = FxRange.Of(0.5f),
                StartSize = FxRange.Of(0.6f),
                EndSize = FxRange.Of(2.6f),
                SizeEase = EaseKind.OutCubic,
            },
            new FxEmitterSpec
            {
                Name = "achievement-stars",
                Sprite = ParticleSprite.Star,
                Ramp = ClassicPalette.GoldGlitter,
                Count = 14,
                Speed = new FxRange(1.5f, 4f),
                Drag = 2.6f,
                Life = new FxRange(0.6f, 1f),
                StartSize = new FxRange(0.16f, 0.2f),
                EndSize = new FxRange(0.32f, 0.42f),
                SizeEase = EaseKind.OutBack,
                RotationSpeed = new FxRange(-180f, 180f),
            },
            new FxEmitterSpec
            {
                Name = "achievement-glitter",
                Sprite = ParticleSprite.Dot,
                Ramp = ClassicPalette.GoldSpark,
                Count = 24,
                Speed = new FxRange(0.8f, 3f),
                Gravity = 1.5f,
                Drag = 1.2f,
                Life = new FxRange(0.6f, 1.1f),
                StartSize = FxRange.Of(0.08f),
                EndSize = FxRange.Of(0.02f),
            },
            new FxEmitterSpec
            {
                Name = "achievement-flash",
                Sprite = ParticleSprite.Glow,
                Blend = ParticleBlend.Additive,
                Ramp = ClassicPalette.WarmFlash,
                Count = 1,
                Life = FxRange.Of(0.3f),
                StartSize = FxRange.Of(1.2f),
                EndSize = FxRange.Of(3f),
                SizeEase = EaseKind.OutCubic,
                IsFlash = true,
                RequiresHighTier = true,
            },
        ],
    };

    /// <summary>
    /// Gets the hint pulse: a warm gold glow that breathes around the hinted tile three times and fades, with a few
    /// twinkles. It plays together with the tile-select pop. Under reduced motion the glow holds steady instead of
    /// breathing.
    /// </summary>
    public static FxEffectPreset HintPulse { get; } = new()
    {
        Id = FxPresetIds.HintPulse,
        Overlay = new FxOverlaySpec
        {
            Kind = FxOverlayKind.HintGlow,
            Duration = 1.6f,
            Color = ClassicPalette.Gold,
            AccentColor = ClassicPalette.GoldPale,
            Amplitude = 0.1f,
            Frequency = 1.9f,
            Curve = EaseKind.OutCubic,
        },
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "hint-twinkles",
                Sprite = ParticleSprite.Twinkle,
                Ramp = ClassicPalette.GoldGlitter,
                Count = 5,
                SpawnShape = FxSpawnShape.Outline,
                IsRadial = true,
                Speed = new FxRange(0.3f, 0.9f),
                Drag = 2.5f,
                Life = new FxRange(0.5f, 0.8f),
                StartSize = new FxRange(0.12f, 0.18f),
                EndSize = FxRange.Of(0.02f),
                SizeEase = EaseKind.OutCubic,
                RotationSpeed = new FxRange(-90f, 90f),
            },
        ],
    };

    /// <summary>
    /// Gets the hint ghost trail: a pale gold ribbon, in proportion to the word trail, that draws itself along a word's
    /// path tile by tile, holds, then fades on its own. It is drawn apart from the selection trail and never selects
    /// anything, and keeps its gold in every look.
    /// </summary>
    public static FxEffectPreset HintTrail { get; } = new()
    {
        Id = FxPresetIds.HintTrail,
        Trail = new FxTrailSpec
        {
            OutlineColor = FxColors.WithOpacity(ClassicPalette.Navy, 0.35f),
            GlowColor = FxColors.WithOpacity(ClassicPalette.Gold, 0.35f),
            BodyColor = FxColors.WithOpacity(ClassicPalette.GoldPale, 0.8f),
            CoreColor = FxColors.WithOpacity(SKColors.White, 0.85f),
            AcceptColor = ClassicPalette.Gold,
            RejectColor = ClassicPalette.Gold,
            OutlineWidth = 0.39f,
            GlowWidth = 0.77f,
            BodyWidth = 0.25f,
            CoreWidth = 0.085f,
            NodeRadius = 0.18f,
            FadeSeconds = 0.55f,
            HeadSlideSeconds = 0.12f,
            PulseCount = 1,
            PulseSpeed = 3.5f,
            HeadEmitter = new FxEmitterSpec
            {
                Name = "hint-trail-motes",
                Sprite = ParticleSprite.Twinkle,
                Ramp = ClassicPalette.GoldGlitter,
                Speed = new FxRange(0.15f, 0.45f),
                Lift = 0.25f,
                Drag = 2.5f,
                Life = new FxRange(0.35f, 0.55f),
                StartSize = new FxRange(0.08f, 0.12f),
                EndSize = FxRange.Of(0f),
            },
            HeadEmitRate = 18f,
            RevealStepSeconds = 0.14f,
            HoldSeconds = 1.3f,
        },
    };

    /// <summary>
    /// Gets the Cipher reveal: when a found word reveals letters, each tile showing one flashes pale gold and pops a gold
    /// ring out of its edge with a few gold twinkles, the tiles one after another (<see cref="RevealStagger"/> apart) so
    /// the reveal runs across the board. The ring is full gold, not pale, so it shows on the light theme's white board
    /// as well as the dark one. It plays beneath the letters, so it never hides the letter that just appeared. Under
    /// reduced motion the ring grows without overshoot and fewer twinkles show.
    /// </summary>
    public static FxEffectPreset CipherReveal { get; } = new()
    {
        Id = FxPresetIds.CipherReveal,
        Overlay = new FxOverlaySpec
        {
            Kind = FxOverlayKind.SelectPop,
            Duration = 0.5f,
            Color = ClassicPalette.Gold,
            AccentColor = ClassicPalette.GoldPale,
            FlashColor = ClassicPalette.GoldPale,
            Amplitude = 0.24f,
            Stagger = RevealStagger,
            Curve = EaseKind.OutBack,
        },
        Emitters =
        [
            new FxEmitterSpec
            {
                Name = "reveal-twinkles",
                Sprite = ParticleSprite.Twinkle,
                Ramp = ClassicPalette.GoldGlitter,
                Count = 5,
                DelayPerIndex = RevealStagger,
                SpawnShape = FxSpawnShape.Outline,
                IsRadial = true,
                Speed = new FxRange(0.5f, 1.3f),
                Drag = 2.8f,
                Life = new FxRange(0.4f, 0.65f),
                StartSize = new FxRange(0.12f, 0.18f),
                EndSize = FxRange.Of(0.02f),
                SizeEase = EaseKind.OutCubic,
                RotationSpeed = new FxRange(-120f, 120f),
            },
        ],
    };

    /// <summary>
    /// Creates a library holding every classic preset.
    /// </summary>
    /// <returns>A new library.</returns>
    public static FxPresetLibrary CreateLibrary()
    {
        var library = new FxPresetLibrary();
        library.Register(TileSelect);
        library.Register(PathTrail);
        library.Register(WordBurst);
        library.Register(InvalidShake);
        library.Register(ScoreFloat);
        library.Register(AchievementSparkle);
        library.Register(HintPulse);
        library.Register(HintTrail);
        library.Register(CipherReveal);
        return library;
    }
}
