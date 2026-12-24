// <copyright file="OverlayCurves.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The time curves of the procedural overlays, shared by the renderer and the diagnostics so tests observe exactly
/// what is drawn.
/// </summary>
internal static class OverlayCurves
{
    private const float SelectFlashPeak = 0.35f;
    private const float AcceptFlashPeak = 0.5f;
    private const float AcceptFlashPortion = 0.35f;
    private const float RejectFlashPeak = 0.35f;
    private const float WiggleDecay = 6f;
    private const float HintGlowFloor = 0.35f;
    private const float HintSteadyStrength = 0.8f;

    /// <summary>
    /// Returns an overlay's normalized progress.
    /// </summary>
    /// <param name="overlay">The overlay.</param>
    /// <param name="time">The world time.</param>
    /// <returns>The progress in [0, 1], or a negative value before it starts.</returns>
    public static float Progress(in TileOverlay overlay, double time)
    {
        double elapsed = time - overlay.Start;
        if (elapsed < 0)
        {
            return -1f;
        }

        return Ease.Clamp01((float)(elapsed / overlay.Duration));
    }

    /// <summary>
    /// Returns the opacity of an overlay's flash fill.
    /// </summary>
    /// <param name="overlay">The overlay.</param>
    /// <param name="time">The world time.</param>
    /// <returns>The opacity in [0, 1]; always zero when flashes are not allowed.</returns>
    public static float FlashAlpha(in TileOverlay overlay, double time)
    {
        float t = Progress(in overlay, time);
        if (!overlay.AllowsFlash || t < 0f)
        {
            return 0f;
        }

        return overlay.Kind switch
        {
            FxOverlayKind.SelectPop => SelectFlashPeak * (1f - Ease.Smoothstep(0f, 0.5f, t)),
            FxOverlayKind.AcceptFlash => AcceptFlashPeak * (1f - Ease.OutCubic(Ease.Clamp01(t / AcceptFlashPortion))),
            FxOverlayKind.RejectWiggle => RejectFlashPeak * (1f - t),
            _ => 0f,
        };
    }

    /// <summary>
    /// Returns the strength of a hint glow: it starts bright, breathes at the overlay's frequency and fades out over
    /// its duration. With flashes off (reduced motion) it holds steady and only fades.
    /// </summary>
    /// <param name="overlay">The overlay.</param>
    /// <param name="time">The world time.</param>
    /// <returns>The glow strength in [0, 1]; zero for other overlays and before it starts.</returns>
    public static float HintGlowStrength(in TileOverlay overlay, double time)
    {
        float t = Progress(in overlay, time);
        if (t < 0f || overlay.Kind != FxOverlayKind.HintGlow)
        {
            return 0f;
        }

        float fade = 1f - Ease.InCubic(t);
        if (!overlay.AllowsFlash)
        {
            return HintSteadyStrength * fade;
        }

        float elapsed = t * overlay.Duration;
        float breath = 0.5f + (0.5f * MathF.Cos(MathF.Tau * overlay.Frequency * elapsed));
        return (HintGlowFloor + ((1f - HintGlowFloor) * breath)) * fade;
    }

    /// <summary>
    /// Returns the horizontal head-shake offset of a reject overlay: a decaying sine.
    /// </summary>
    /// <param name="overlay">The overlay.</param>
    /// <param name="time">The world time.</param>
    /// <returns>The offset in device-independent pixels; zero when motion is not allowed.</returns>
    public static float WiggleOffset(in TileOverlay overlay, double time)
    {
        float t = Progress(in overlay, time);
        if (!overlay.AllowsMotion || t <= 0f || overlay.Kind != FxOverlayKind.RejectWiggle)
        {
            return 0f;
        }

        float elapsed = t * overlay.Duration;
        return overlay.Amplitude * MathF.Exp(-WiggleDecay * t) * MathF.Sin(MathF.Tau * overlay.Frequency * elapsed);
    }
}
