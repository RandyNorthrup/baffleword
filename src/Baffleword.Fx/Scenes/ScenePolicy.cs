// <copyright file="ScenePolicy.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

using Baffleword.Fx.Engine;

/// <summary>
/// What a living scene may do, from the player's effects quality and reduced-motion preferences. Reduced motion
/// shows a still picture: no drift and no ambient particles. The Low tier keeps the picture still too and thins the
/// particles. The drift is a shader pass, so like the effects' shader passes it needs the High tier on a GPU canvas
/// (or a host that opts in to running it on the CPU).
/// </summary>
/// <param name="Quality">The resolved quality tier.</param>
/// <param name="Drifts">Whether the parallax drift runs.</param>
/// <param name="ShowsParticles">Whether ambient particles are drawn.</param>
/// <param name="ParticleScale">The share of the ambient particles kept: all on High, fewer on Low.</param>
public readonly record struct ScenePolicy(FxQuality Quality, bool Drifts, bool ShowsParticles, float ParticleScale)
{
    /// <summary>
    /// Resolves the policy.
    /// </summary>
    /// <param name="mode">The effects-quality preference.</param>
    /// <param name="reducedMotion">Whether reduced motion is on.</param>
    /// <param name="hasGpu">Whether the canvas is GPU-backed.</param>
    /// <param name="shadersOnRaster">Whether the host lets shader passes run on a CPU canvas.</param>
    /// <param name="hasDepth">Whether the scene has a depth map to drift by.</param>
    /// <returns>The policy.</returns>
    public static ScenePolicy Resolve(FxQualityMode mode, bool reducedMotion, bool hasGpu, bool shadersOnRaster, bool hasDepth)
    {
        FxQuality tier = FxRenderPolicy.ResolveTier(mode, hasGpu);
        bool shaders = tier == FxQuality.High && (hasGpu || shadersOnRaster);
        return new ScenePolicy(
            tier,
            Drifts: !reducedMotion && shaders && hasDepth,
            ShowsParticles: !reducedMotion,
            ParticleScale: tier == FxQuality.High ? 1f : FxRenderPolicy.LowTierParticleFraction);
    }
}
