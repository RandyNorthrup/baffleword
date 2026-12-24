// <copyright file="FxEffectPreset.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;

/// <summary>
/// A complete effect as data: particle layers, an optional procedural overlay or trail, and juice. Intensity
/// (0 to 1, for example from word length) scales the layers and the shake.
/// </summary>
public sealed record FxEffectPreset
{
    /// <summary>Gets the unique preset identifier.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the particle layers.</summary>
    public ImmutableArray<FxEmitterSpec> Emitters { get; init; } = [];

    /// <summary>Gets the procedural overlay.</summary>
    public FxOverlaySpec Overlay { get; init; } = FxOverlaySpec.None;

    /// <summary>Gets the selection-path trail, for trail presets.</summary>
    public FxTrailSpec? Trail { get; init; }

    /// <summary>Gets the steady ambient emission, for a scene's ambient presets.</summary>
    public FxAmbientSpec? Ambient { get; init; }

    /// <summary>Gets the screen-shake trauma added at intensity 0.</summary>
    public float Shake { get; init; }

    /// <summary>Gets the extra trauma added at intensity 1.</summary>
    public float ShakePerIntensity { get; init; }

    /// <summary>Gets the hit-stop, if any.</summary>
    public FxHitStopSpec? HitStop { get; init; }
}
