// <copyright file="FxQuality.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The resolved quality tier the engine renders with.
/// </summary>
public enum FxQuality
{
    /// <summary>GPU tier: full particles, SkSL shimmer and glow, blurred trail glow.</summary>
    High,

    /// <summary>CPU raster tier: 60% particles, no shader or blur passes.</summary>
    Low,
}
