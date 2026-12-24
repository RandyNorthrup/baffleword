// <copyright file="FxEngineOptions.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Construction options of an <see cref="FxEngine"/>.
/// </summary>
public sealed record FxEngineOptions
{
    /// <summary>The default random seed.</summary>
    public const uint DefaultSeed = 0x0B0661E5u;

    /// <summary>The default particle pool capacity.</summary>
    public const int DefaultParticleCapacity = 4096;

    /// <summary>Gets the random seed; the same seed and inputs always render the same frames.</summary>
    public uint Seed { get; init; } = DefaultSeed;

    /// <summary>Gets the fixed particle capacity (at most 16383); a full pool recycles live particles.</summary>
    public int ParticleCapacity { get; init; } = DefaultParticleCapacity;

    /// <summary>Gets the presets; <see langword="null"/> uses <see cref="ClassicPresets.CreateLibrary"/>.</summary>
    public FxPresetLibrary? Presets { get; init; }

    /// <summary>Gets which preset plays for each event.</summary>
    public FxPresetBindings Bindings { get; init; } = FxPresetBindings.Classic;

    /// <summary>
    /// Gets the sprite sheets sprite and coin events play from; <see langword="null"/> plays none. The library is shared
    /// and outlives the engine, which never disposes it.
    /// </summary>
    public SpriteLibrary? Sprites { get; init; }

    /// <summary>
    /// Gets a scene's particle sheet, whose frames sheet particles are drawn from; <see langword="null"/> draws none. The
    /// engine copies its frames when it is created and never disposes it.
    /// </summary>
    public FxParticleSheet? ParticleSheet { get; init; }

    /// <summary>Gets the initial quality preference.</summary>
    public FxQualityMode Quality { get; init; } = FxQualityMode.Auto;

    /// <summary>Gets a value indicating whether reduced motion starts on.</summary>
    public bool ReducedMotion { get; init; }

    /// <summary>Gets the tile size assumed before any event carries one, in device-independent pixels.</summary>
    public float DefaultUnitSize { get; init; } = FxService.DefaultUnitSize;

    /// <summary>Gets a value indicating whether the first rendered frame runs a warm-up pass first.</summary>
    public bool WarmupOnFirstFrame { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether SkSL passes may run on a raster (CPU) canvas. Off by default: they cost 10 to 30 ms
    /// a frame there. Turn on for offscreen captures and tests of the High tier.
    /// </summary>
    public bool AllowShadersOnRaster { get; init; }

    /// <summary>Gets how many steps each preset is simulated before its warm-up frame.</summary>
    public int WarmupSteps { get; init; } = 6;
}
