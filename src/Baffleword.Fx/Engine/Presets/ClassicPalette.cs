// <copyright file="ClassicPalette.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// The classic effects palette, matched to the app theme (primary blue, gold, success green, error red) and chosen
/// to read on both the light (#F7F9FC) and dark (#1A1F26) backgrounds.
/// </summary>
public static class ClassicPalette
{
    /// <summary>Gets the primary blue.</summary>
    public static SKColor Blue { get; } = FxColors.Hex(0x4A9BD9);

    /// <summary>Gets the light primary blue.</summary>
    public static SKColor BlueLight { get; } = FxColors.Hex(0x6BB0E5);

    /// <summary>Gets the pale ice blue.</summary>
    public static SKColor BluePale { get; } = FxColors.Hex(0xBFE2FF);

    /// <summary>Gets the gold.</summary>
    public static SKColor Gold { get; } = FxColors.Hex(0xF0C040);

    /// <summary>Gets the pale gold highlight.</summary>
    public static SKColor GoldPale { get; } = FxColors.Hex(0xFFF1B0);

    /// <summary>Gets the deep amber.</summary>
    public static SKColor Amber { get; } = FxColors.Hex(0xE8891C);

    /// <summary>Gets the success green.</summary>
    public static SKColor Green { get; } = FxColors.Hex(0x4CAF82);

    /// <summary>Gets the error red.</summary>
    public static SKColor Red { get; } = FxColors.Hex(0xE05C5C);

    /// <summary>Gets the deep navy used under the trail for contrast.</summary>
    public static SKColor Navy { get; } = FxColors.Hex(0x1C4A7A);

    /// <summary>Gets the dark slate used for outlines.</summary>
    public static SKColor Slate { get; } = FxColors.Hex(0x3D4551);

    /// <summary>Gets the blue spark ramp of the select pop.</summary>
    public static ColorRamp SelectSpark { get; } = new(
        new FxColorStop(0f, FxColors.Hex(0x00FFFFFF)),
        new FxColorStop(0.08f, FxColors.Hex(0xFFBFE2FF)),
        new FxColorStop(0.45f, FxColors.Hex(0xFF4A9BD9)),
        new FxColorStop(1f, FxColors.Hex(0x004A9BD9)));

    /// <summary>Gets the ramp of the trail-head motes.</summary>
    public static ColorRamp TrailMote { get; } = new(
        new FxColorStop(0f, FxColors.Hex(0x006BB0E5)),
        new FxColorStop(0.1f, FxColors.Hex(0xCCBFE2FF)),
        new FxColorStop(0.6f, FxColors.Hex(0xB04A9BD9)),
        new FxColorStop(1f, FxColors.Hex(0x004A9BD9)));

    /// <summary>Gets the gold spark ramp of the word burst.</summary>
    public static ColorRamp GoldSpark { get; } = new(
        new FxColorStop(0f, FxColors.Hex(0xFFFFFFFF)),
        new FxColorStop(0.15f, FxColors.Hex(0xFFFFE58A)),
        new FxColorStop(0.55f, FxColors.Hex(0xE6F0C040)),
        new FxColorStop(1f, FxColors.Hex(0x00E8891C)));

    /// <summary>Gets the gold glitter ramp (fades in and out).</summary>
    public static ColorRamp GoldGlitter { get; } = new(
        new FxColorStop(0f, FxColors.Hex(0x00FFF6C8)),
        new FxColorStop(0.15f, FxColors.Hex(0xFFFFF6C8)),
        new FxColorStop(0.5f, FxColors.Hex(0xCCF0C040)),
        new FxColorStop(1f, FxColors.Hex(0x00E8891C)));

    /// <summary>Gets the warm additive flash ramp.</summary>
    public static ColorRamp WarmFlash { get; } = new(
        new FxColorStop(0f, FxColors.Hex(0x80FFF4C2)),
        new FxColorStop(0.3f, FxColors.Hex(0x50FFE08A)),
        new FxColorStop(1f, FxColors.Hex(0x00FFC94A)));

    /// <summary>Gets the gold ring ramp.</summary>
    public static ColorRamp GoldRing { get; } = new(
        new FxColorStop(0f, FxColors.Hex(0xFFFFF6C8)),
        new FxColorStop(0.3f, FxColors.Hex(0xCCF0C040)),
        new FxColorStop(1f, FxColors.Hex(0x00E8891C)));

    /// <summary>Gets the red dust ramp of the invalid shake.</summary>
    public static ColorRamp RejectDust { get; } = ColorRamp.Solid(FxColors.Hex(0xE05C5C), 0.5f);

    /// <summary>Gets the confetti colors.</summary>
    public static IReadOnlyList<ColorRamp> Confetti { get; } =
    [
        ColorRamp.Solid(FxColors.Hex(0x4A9BD9), 0.8f),
        ColorRamp.Solid(FxColors.Hex(0xF0C040), 0.8f),
        ColorRamp.Solid(FxColors.Hex(0x4CAF82), 0.8f),
        ColorRamp.Solid(FxColors.Hex(0xE05C5C), 0.8f),
        ColorRamp.Solid(FxColors.Hex(0x6BC6F0), 0.8f),
        ColorRamp.Solid(FxColors.Hex(0x9B7BE0), 0.8f),
    ];
}
