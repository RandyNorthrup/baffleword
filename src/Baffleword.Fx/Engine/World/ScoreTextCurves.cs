// <copyright file="ScoreTextCurves.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The time curves of a floating score label.
/// </summary>
internal static class ScoreTextCurves
{
    private const float PopPortion = 0.25f;
    private const float FadeStart = 0.7f;
    private const float GentleFadeIn = 0.12f;

    /// <summary>
    /// Returns a label's normalized progress.
    /// </summary>
    /// <param name="text">The label.</param>
    /// <param name="time">The world time.</param>
    /// <returns>The progress in [0, 1].</returns>
    public static float Progress(in ScoreText text, double time) =>
        Ease.Clamp01((float)((time - text.Start) / text.Duration));

    /// <summary>
    /// Returns the uniform scale: an overshooting pop-in, or a constant 1 without overshoot.
    /// </summary>
    /// <param name="text">The label.</param>
    /// <param name="time">The world time.</param>
    /// <returns>The scale.</returns>
    public static float Scale(in ScoreText text, double time)
    {
        if (!text.AllowsOvershoot)
        {
            return 1f;
        }

        return Ease.Apply(text.Curve, Ease.Clamp01(Progress(in text, time) / PopPortion));
    }

    /// <summary>
    /// Returns the upward offset.
    /// </summary>
    /// <param name="text">The label.</param>
    /// <param name="time">The world time.</param>
    /// <returns>The offset in device-independent pixels (negative is up).</returns>
    public static float OffsetY(in ScoreText text, double time) => -text.Rise * Ease.OutCubic(Progress(in text, time));

    /// <summary>
    /// Returns the opacity.
    /// </summary>
    /// <param name="text">The label.</param>
    /// <param name="time">The world time.</param>
    /// <returns>The opacity in [0, 1].</returns>
    public static float Alpha(in ScoreText text, double time)
    {
        float t = Progress(in text, time);
        float fadeOut = 1f - Ease.Smoothstep(FadeStart, 1f, t);
        return text.AllowsOvershoot ? fadeOut : fadeOut * Ease.Smoothstep(0f, GentleFadeIn, t);
    }
}
