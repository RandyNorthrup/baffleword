// <copyright file="FxQualityMode.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// The player's effects-quality preference. It is independent of reduced motion.
/// </summary>
public enum FxQualityMode
{
    /// <summary>High when the host canvas is GPU-backed, otherwise Low.</summary>
    Auto,

    /// <summary>Full particle counts, SkSL shimmer and glow, blurred trail glow.</summary>
    High,

    /// <summary>CPU-friendly tier: fewer particles and no shader or blur passes.</summary>
    Low,
}
