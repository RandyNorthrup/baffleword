// <copyright file="AmbientPresets.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;

/// <summary>
/// The ambient particle presets that bring a scene to life. Each look names one. They are quiet by design: small,
/// translucent and slow, so they never compete with the board or read as gameplay. Sizes and speeds are in units of the
/// scene's shorter edge (1 unit is the full height of a landscape window).
/// </summary>
public static class AmbientPresets
{
    /// <summary>The id of <see cref="DustMotes"/>.</summary>
    public const string DustMotesId = "ambient.dust-motes";

    /// <summary>The id of <see cref="CafeSteam"/>.</summary>
    public const string CafeSteamId = "ambient.cafe-steam";

    /// <summary>The id of <see cref="HallGlints"/>.</summary>
    public const string HallGlintsId = "ambient.hall-glints";

    /// <summary>Gets warm dust drifting through the sunlit tabletop.</summary>
    public static FxEffectPreset DustMotes { get; } = new()
    {
        Id = DustMotesId,
        Ambient = new FxAmbientSpec
        {
            RatePerMegapixel = 7f,
            Particles = new FxEmitterSpec
            {
                Name = "dust-motes",
                Sprite = ParticleSprite.Dot,
                Ramp = Fade(FxColors.Hex(0xFFF3D2), peak: 0.55f),
                SpawnShape = FxSpawnShape.Area,
                Life = new FxRange(6f, 10f),
                Speed = new FxRange(0.006f, 0.016f),
                Direction = new FxRange(-120f, -40f),
                Turbulence = 0.012f,
                StartSize = new FxRange(0.004f, 0.009f),
                EndSize = new FxRange(0.003f, 0.007f),
            },
        },
    };

    /// <summary>Gets soft warm steam rising over the café.</summary>
    public static FxEffectPreset CafeSteam { get; } = new()
    {
        Id = CafeSteamId,
        Ambient = new FxAmbientSpec
        {
            RatePerMegapixel = 3f,
            Region = new FxRect(0f, 0.35f, 1f, 0.65f),
            Particles = new FxEmitterSpec
            {
                Name = "cafe-steam",
                Sprite = ParticleSprite.Glow,
                Ramp = Fade(FxColors.Hex(0xFFF0DC), peak: 0.22f),
                SpawnShape = FxSpawnShape.Area,
                Life = new FxRange(5f, 8f),
                Speed = new FxRange(0.01f, 0.025f),
                Direction = new FxRange(-100f, -80f),
                Turbulence = 0.01f,
                StartSize = new FxRange(0.03f, 0.05f),
                EndSize = new FxRange(0.07f, 0.11f),
                SizeEase = EaseKind.OutCubic,
            },
        },
    };

    /// <summary>Gets slow gold glints twinkling in the championship hall.</summary>
    public static FxEffectPreset HallGlints { get; } = new()
    {
        Id = HallGlintsId,
        Ambient = new FxAmbientSpec
        {
            RatePerMegapixel = 4f,
            Particles = new FxEmitterSpec
            {
                Name = "hall-glints",
                Sprite = ParticleSprite.Twinkle,
                Ramp = Fade(FxColors.Hex(0xFFE9A6), peak: 0.7f),
                SpawnShape = FxSpawnShape.Area,
                Life = new FxRange(3f, 6f),
                Speed = new FxRange(0.002f, 0.006f),
                Direction = new FxRange(-110f, -70f),
                StartSize = new FxRange(0.008f, 0.016f),
                EndSize = new FxRange(0.004f, 0.008f),
                RotationSpeed = new FxRange(-20f, 20f),
            },
        },
    };

    /// <summary>Gets every ambient preset.</summary>
    public static ImmutableArray<FxEffectPreset> All { get; } = [DustMotes, CafeSteam, HallGlints];

    /// <summary>Gets the ids of every ambient preset.</summary>
    public static ImmutableArray<string> Ids { get; } = [.. All.Select(preset => preset.Id)];

    /// <summary>
    /// Creates a library holding every ambient preset.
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

    private static ColorRamp Fade(SkiaSharp.SKColor color, float peak)
    {
        byte alpha = (byte)MathF.Round(255f * peak);
        return new ColorRamp(
            new FxColorStop(0f, color.WithAlpha(0)),
            new FxColorStop(0.25f, color.WithAlpha(alpha)),
            new FxColorStop(0.75f, color.WithAlpha(alpha)),
            new FxColorStop(1f, color.WithAlpha(0)));
    }
}
