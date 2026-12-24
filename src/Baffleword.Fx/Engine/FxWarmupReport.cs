// <copyright file="FxWarmupReport.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;

/// <summary>
/// What a warm-up pass did.
/// </summary>
/// <param name="PresetIds">The presets rendered, in order; each exactly once.</param>
/// <param name="Width">The offscreen width in device pixels (the target size).</param>
/// <param name="Height">The offscreen height in device pixels (the target size).</param>
/// <param name="UsedGpu">Whether the offscreen surface was GPU-backed.</param>
/// <param name="FramesRendered">The number of offscreen frames drawn.</param>
/// <param name="Elapsed">The wall-clock duration.</param>
public sealed record FxWarmupReport(
    ImmutableArray<string> PresetIds,
    int Width,
    int Height,
    bool UsedGpu,
    int FramesRendered,
    TimeSpan Elapsed)
{
    /// <summary>Gets the sprite sheets uploaded and drawn once, in name order; empty for a layer without sheets.</summary>
    public ImmutableArray<string> SpriteSheets { get; init; } = [];
}
