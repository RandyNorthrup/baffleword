// <copyright file="Ease.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Easing curves (Penner family plus a damped spring). Every curve maps 0 to 0 and 1 to 1; back, elastic, bounce
/// and spring curves leave [0, 1] in between. All functions are pure and allocation-free.
/// </summary>
public static class Ease
{
    /// <summary>The default overshoot of the back curves (about 10%).</summary>
    public const float DefaultBackOvershoot = 1.70158f;

    /// <summary>The default decay rate of <see cref="Spring(float)"/>.</summary>
    public const float DefaultSpringDamping = 6f;

    /// <summary>The default angular frequency of <see cref="Spring(float)"/>, in radians per unit of t.</summary>
    public const float DefaultSpringFrequency = 12f;

    private const float InOutBackOvershoot = DefaultBackOvershoot * 1.525f;
    private const float ElasticPeriod = 2f * MathF.PI / 3f;
    private const float InOutElasticPeriod = 2f * MathF.PI / 4.5f;
    private const float BounceScale = 7.5625f;
    private const float BounceSpan = 2.75f;

    /// <summary>
    /// Clamps a value to [0, 1].
    /// </summary>
    /// <param name="t">The value.</param>
    /// <returns>The clamped value.</returns>
    public static float Clamp01(float t) => Math.Clamp(t, 0f, 1f);

    /// <summary>
    /// Linear interpolation.
    /// </summary>
    /// <param name="from">The value at <paramref name="t"/> = 0.</param>
    /// <param name="to">The value at <paramref name="t"/> = 1.</param>
    /// <param name="t">The interpolation factor.</param>
    /// <returns>The interpolated value.</returns>
    public static float Lerp(float from, float to, float t) => from + ((to - from) * t);

    /// <summary>
    /// Normalized progress of a time through an interval.
    /// </summary>
    /// <param name="time">The current time.</param>
    /// <param name="start">The interval start.</param>
    /// <param name="duration">The interval length; must be positive.</param>
    /// <returns>The progress clamped to [0, 1].</returns>
    public static float Progress(float time, float start, float duration) => Clamp01((time - start) / duration);

    /// <summary>
    /// Hermite smoothstep between two edges.
    /// </summary>
    /// <param name="edge0">The edge mapped to 0.</param>
    /// <param name="edge1">The edge mapped to 1.</param>
    /// <param name="x">The input.</param>
    /// <returns>The smoothed value in [0, 1].</returns>
    public static float Smoothstep(float edge0, float edge1, float x)
    {
        float t = Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - (2f * t));
    }

    /// <summary>Quadratic acceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InQuad(float t) => t * t;

    /// <summary>Quadratic deceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float OutQuad(float t) => 1f - ((1f - t) * (1f - t));

    /// <summary>Quadratic acceleration then deceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InOutQuad(float t) => t < 0.5f ? 2f * t * t : 1f - (Square((-2f * t) + 2f) / 2f);

    /// <summary>Cubic acceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InCubic(float t) => t * t * t;

    /// <summary>Cubic deceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float OutCubic(float t)
    {
        float u = 1f - t;
        return 1f - (u * u * u);
    }

    /// <summary>Cubic acceleration then deceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - (Cube((-2f * t) + 2f) / 2f);

    /// <summary>Exponential acceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InExpo(float t) => t <= 0f ? 0f : MathF.Pow(2f, (10f * t) - 10f);

    /// <summary>Exponential deceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float OutExpo(float t) => t >= 1f ? 1f : 1f - MathF.Pow(2f, -10f * t);

    /// <summary>Exponential acceleration then deceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InOutExpo(float t)
    {
        if (t <= 0f || t >= 1f)
        {
            return Clamp01(t);
        }

        return t < 0.5f ? MathF.Pow(2f, (20f * t) - 10f) / 2f : (2f - MathF.Pow(2f, (-20f * t) + 10f)) / 2f;
    }

    /// <summary>Pulls back below 0 before moving.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InBack(float t) => InBack(t, DefaultBackOvershoot);

    /// <summary>Pulls back below 0 before moving.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <param name="overshoot">The overshoot amount; larger pulls back further.</param>
    /// <returns>The eased value.</returns>
    public static float InBack(float t, float overshoot) => ((overshoot + 1f) * t * t * t) - (overshoot * t * t);

    /// <summary>Overshoots past 1 and settles.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float OutBack(float t) => OutBack(t, DefaultBackOvershoot);

    /// <summary>Overshoots past 1 and settles.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <param name="overshoot">The overshoot amount; larger overshoots further.</param>
    /// <returns>The eased value.</returns>
    public static float OutBack(float t, float overshoot)
    {
        float u = t - 1f;
        return 1f + ((overshoot + 1f) * u * u * u) + (overshoot * u * u);
    }

    /// <summary>Undershoots at the start and overshoots at the end.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InOutBack(float t)
    {
        const float S = InOutBackOvershoot;
        if (t < 0.5f)
        {
            return Square(2f * t) * ((((S + 1f) * 2f) * t) - S) / 2f;
        }

        return ((Square((2f * t) - 2f) * (((S + 1f) * ((t * 2f) - 2f)) + S)) + 2f) / 2f;
    }

    /// <summary>Elastic wind-up.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InElastic(float t)
    {
        if (t <= 0f || t >= 1f)
        {
            return Clamp01(t);
        }

        return -MathF.Pow(2f, (10f * t) - 10f) * MathF.Sin(((t * 10f) - 10.75f) * ElasticPeriod);
    }

    /// <summary>Elastic overshoot that rings down.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float OutElastic(float t)
    {
        if (t <= 0f || t >= 1f)
        {
            return Clamp01(t);
        }

        return (MathF.Pow(2f, -10f * t) * MathF.Sin(((t * 10f) - 0.75f) * ElasticPeriod)) + 1f;
    }

    /// <summary>Elastic at both ends.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InOutElastic(float t)
    {
        if (t <= 0f || t >= 1f)
        {
            return Clamp01(t);
        }

        float wave = MathF.Sin(((20f * t) - 11.125f) * InOutElasticPeriod);
        return t < 0.5f
            ? -(MathF.Pow(2f, (20f * t) - 10f) * wave) / 2f
            : (MathF.Pow(2f, (-20f * t) + 10f) * wave / 2f) + 1f;
    }

    /// <summary>Bounces to rest at the end.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float OutBounce(float t)
    {
        if (t < 1f / BounceSpan)
        {
            return BounceScale * t * t;
        }

        if (t < 2f / BounceSpan)
        {
            float u = t - (1.5f / BounceSpan);
            return (BounceScale * u * u) + 0.75f;
        }

        if (t < 2.5f / BounceSpan)
        {
            float u = t - (2.25f / BounceSpan);
            return (BounceScale * u * u) + 0.9375f;
        }

        float v = t - (2.625f / BounceSpan);
        return (BounceScale * v * v) + 0.984375f;
    }

    /// <summary>Bounces at the start.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InBounce(float t) => 1f - OutBounce(1f - t);

    /// <summary>Bounces at both ends.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InOutBounce(float t) =>
        t < 0.5f ? (1f - OutBounce(1f - (2f * t))) / 2f : (1f + OutBounce((2f * t) - 1f)) / 2f;

    /// <summary>Sine deceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float OutSine(float t) => MathF.Sin(t * MathF.PI / 2f);

    /// <summary>Sine acceleration then deceleration.</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float InOutSine(float t) => -(MathF.Cos(MathF.PI * t) - 1f) / 2f;

    /// <summary>Damped spring response with the default damping and frequency (about 20% overshoot).</summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float Spring(float t) => Spring(t, DefaultSpringDamping, DefaultSpringFrequency);

    /// <summary>
    /// Damped spring response <c>1 - e^(-damping·t)·cos(frequency·t)</c>, corrected so it ends exactly at 1.
    /// </summary>
    /// <param name="t">Progress in [0, 1].</param>
    /// <param name="damping">The decay rate; higher settles faster with less overshoot.</param>
    /// <param name="frequency">The angular frequency; higher rings faster.</param>
    /// <returns>The eased value.</returns>
    public static float Spring(float t, float damping, float frequency)
    {
        float residual = 1f - SpringRaw(1f, damping, frequency);
        return SpringRaw(t, damping, frequency) + (t * residual);
    }

    /// <summary>
    /// Evaluates a curve selected by data.
    /// </summary>
    /// <param name="kind">The curve.</param>
    /// <param name="t">Progress in [0, 1].</param>
    /// <returns>The eased value.</returns>
    public static float Apply(EaseKind kind, float t) => kind switch
    {
        EaseKind.InQuad => InQuad(t),
        EaseKind.OutQuad => OutQuad(t),
        EaseKind.InOutQuad => InOutQuad(t),
        EaseKind.InCubic => InCubic(t),
        EaseKind.OutCubic => OutCubic(t),
        EaseKind.InOutCubic => InOutCubic(t),
        EaseKind.InExpo => InExpo(t),
        EaseKind.OutExpo => OutExpo(t),
        EaseKind.InOutExpo => InOutExpo(t),
        EaseKind.InBack => InBack(t),
        EaseKind.OutBack => OutBack(t),
        EaseKind.InOutBack => InOutBack(t),
        EaseKind.InElastic => InElastic(t),
        EaseKind.OutElastic => OutElastic(t),
        EaseKind.InOutElastic => InOutElastic(t),
        EaseKind.InBounce => InBounce(t),
        EaseKind.OutBounce => OutBounce(t),
        EaseKind.InOutBounce => InOutBounce(t),
        EaseKind.OutSine => OutSine(t),
        EaseKind.InOutSine => InOutSine(t),
        EaseKind.Spring => Spring(t),
        _ => t,
    };

    /// <summary>
    /// Returns whether a curve leaves [0, 1] (overshoot, undershoot or bounce).
    /// </summary>
    /// <param name="kind">The curve.</param>
    /// <returns><see langword="true"/> for back, elastic, bounce and spring curves.</returns>
    public static bool Overshoots(EaseKind kind) => kind is (>= EaseKind.InBack and <= EaseKind.InOutBounce)
        or EaseKind.Spring;

    /// <summary>
    /// Maps a curve to the closest curve that stays within [0, 1], used under reduced motion.
    /// </summary>
    /// <param name="kind">The curve.</param>
    /// <returns>The curve itself when it does not overshoot, otherwise the matching cubic.</returns>
    public static EaseKind WithoutOvershoot(EaseKind kind) => kind switch
    {
        EaseKind.InBack or EaseKind.InElastic or EaseKind.InBounce => EaseKind.InCubic,
        EaseKind.InOutBack or EaseKind.InOutElastic or EaseKind.InOutBounce => EaseKind.InOutCubic,
        EaseKind.OutBack or EaseKind.OutElastic or EaseKind.OutBounce or EaseKind.Spring => EaseKind.OutCubic,
        _ => kind,
    };

    private static float SpringRaw(float t, float damping, float frequency) =>
        1f - (MathF.Exp(-damping * t) * MathF.Cos(frequency * t));

    private static float Square(float x) => x * x;

    private static float Cube(float x) => x * x * x;
}
