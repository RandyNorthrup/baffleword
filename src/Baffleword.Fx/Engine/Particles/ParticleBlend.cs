// <copyright file="ParticleBlend.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The blend group a particle is drawn in; each group is one batched draw call.
/// </summary>
public enum ParticleBlend
{
    /// <summary>Normal alpha blending; reads on light and dark backgrounds.</summary>
    Alpha,

    /// <summary>Additive light; glows on dark backgrounds and vanishes on white, so use it for highlights only.</summary>
    Additive,
}
