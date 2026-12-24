// <copyright file="FxRenderPolicy.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// What the engine may draw, derived from the quality tier and the reduced-motion preference. The two inputs are
/// independent: the tier decides cost (particle budget, shaders), reduced motion decides comfort (no shake,
/// hit-stop, flashes or overshoot, and fewer particles), and each applies on top of the other.
/// </summary>
/// <param name="Quality">The resolved quality tier.</param>
/// <param name="ReducedMotion">Whether reduced motion is on.</param>
/// <param name="ShadersAvailable">
/// Whether SkSL passes may run: true on a GPU canvas. On a raster canvas SkSL runs on the CPU at 10 to 30 ms a
/// frame, so even an explicit High preference draws without them unless the host opts in (offscreen captures).
/// </param>
public readonly record struct FxRenderPolicy(FxQuality Quality, bool ReducedMotion, bool ShadersAvailable = true)
{
    /// <summary>The share of particles kept under reduced motion.</summary>
    public const float ReducedMotionParticleFraction = 0.35f;

    /// <summary>The share of particles kept on the Low tier.</summary>
    public const float LowTierParticleFraction = 0.6f;

    /// <summary>Gets the multiplier applied to every emitter's particle count.</summary>
    public float ParticleScale =>
        (Quality == FxQuality.High ? 1f : LowTierParticleFraction) * (ReducedMotion ? ReducedMotionParticleFraction : 1f);

    /// <summary>Gets a value indicating whether screen shake and tile wiggles may move anything.</summary>
    public bool AllowsShake => !ReducedMotion;

    /// <summary>Gets a value indicating whether hit-stop may change the time scale.</summary>
    public bool AllowsHitStop => !ReducedMotion;

    /// <summary>Gets a value indicating whether flashes (bright, short fills and glows) may be drawn.</summary>
    public bool AllowsFlash => !ReducedMotion;

    /// <summary>Gets a value indicating whether overshooting and bouncing curves may be used.</summary>
    public bool AllowsOvershoot => !ReducedMotion;

    /// <summary>Gets a value indicating whether moving highlights such as shimmer sweeps and trail pulses run.</summary>
    public bool AllowsSweeps => !ReducedMotion && UsesShaders;

    /// <summary>Gets a value indicating whether SkSL shader effects are drawn.</summary>
    public bool UsesShaders => Quality == FxQuality.High && ShadersAvailable;

    /// <summary>Gets a value indicating whether blurred glows are drawn.</summary>
    public bool UsesBlur => Quality == FxQuality.High;

    /// <summary>
    /// Resolves the player's preference to a tier. Auto picks High exactly when the host canvas is GPU-backed.
    /// </summary>
    /// <param name="mode">The preference.</param>
    /// <param name="hasGpu">Whether the host canvas has a GPU context.</param>
    /// <returns>The tier.</returns>
    public static FxQuality ResolveTier(FxQualityMode mode, bool hasGpu) => mode switch
    {
        FxQualityMode.High => FxQuality.High,
        FxQualityMode.Low => FxQuality.Low,
        _ => hasGpu ? FxQuality.High : FxQuality.Low,
    };

    /// <summary>
    /// Returns the curve to use for a preset curve under this policy.
    /// </summary>
    /// <param name="kind">The preset's curve.</param>
    /// <returns>The curve, without overshoot when reduced motion is on.</returns>
    public EaseKind AdjustEase(EaseKind kind) => AllowsOvershoot ? kind : Ease.WithoutOvershoot(kind);

    /// <summary>
    /// Scales a particle count, keeping at least one particle for any non-empty layer.
    /// </summary>
    /// <param name="count">The preset's count.</param>
    /// <returns>The count to spawn.</returns>
    public int ScaleCount(float count) => count <= 0f ? 0 : Math.Max(1, (int)MathF.Round(count * ParticleScale));
}
