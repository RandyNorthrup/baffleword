// <copyright file="FxShaderParameters.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// The inputs of a shader effect, in the effect's local space: a rounded rectangle at the origin, a progress value
/// for animated effects, a falloff distance and a color. Distances are in device-independent pixels.
/// </summary>
/// <param name="Width">The rectangle width.</param>
/// <param name="Height">The rectangle height.</param>
/// <param name="CornerRadius">The corner radius.</param>
/// <param name="Progress">The animation progress in [0, 1].</param>
/// <param name="Spread">The falloff distance, for glows.</param>
/// <param name="Color">The color.</param>
public readonly record struct FxShaderParameters(
    float Width,
    float Height,
    float CornerRadius,
    float Progress,
    float Spread,
    SKColor Color)
{
    /// <summary>The number of distinct progress values kept per animation.</summary>
    public const int ProgressSteps = 32;

    private const float DistanceStep = 0.5f;

    /// <summary>
    /// Snaps the parameters to a coarse grid (half pixels, 1/32 progress) so animated effects reuse a small, finite
    /// set of shaders. Visually indistinguishable at 60 frames per second.
    /// </summary>
    /// <returns>The snapped parameters.</returns>
    public FxShaderParameters Quantized() => new(
        Snap(Width),
        Snap(Height),
        Snap(CornerRadius),
        MathF.Round(Ease.Clamp01(Progress) * ProgressSteps) / ProgressSteps,
        Snap(Spread),
        Color);

    /// <summary>
    /// Returns the color as premultiplied RGBA floats, as the built-in SkSL effects expect.
    /// </summary>
    /// <returns>The premultiplied color.</returns>
    public float[] PremultipliedColor()
    {
        float alpha = Color.Alpha / 255f;
        return [Color.Red / 255f * alpha, Color.Green / 255f * alpha, Color.Blue / 255f * alpha, alpha];
    }

    private static float Snap(float value) => MathF.Round(value / DistanceStep) * DistanceStep;
}
