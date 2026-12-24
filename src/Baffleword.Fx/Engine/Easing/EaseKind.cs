// <copyright file="EaseKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Selects an easing curve for data-driven presets. See <see cref="Ease"/> for the curves.
/// </summary>
public enum EaseKind
{
    /// <summary>No easing.</summary>
    Linear,

    /// <summary>Quadratic acceleration.</summary>
    InQuad,

    /// <summary>Quadratic deceleration.</summary>
    OutQuad,

    /// <summary>Quadratic acceleration then deceleration.</summary>
    InOutQuad,

    /// <summary>Cubic acceleration.</summary>
    InCubic,

    /// <summary>Cubic deceleration.</summary>
    OutCubic,

    /// <summary>Cubic acceleration then deceleration.</summary>
    InOutCubic,

    /// <summary>Exponential acceleration.</summary>
    InExpo,

    /// <summary>Exponential deceleration.</summary>
    OutExpo,

    /// <summary>Exponential acceleration then deceleration.</summary>
    InOutExpo,

    /// <summary>Pulls back before moving (undershoots below 0).</summary>
    InBack,

    /// <summary>Overshoots past 1 and settles.</summary>
    OutBack,

    /// <summary>Undershoots at the start and overshoots at the end.</summary>
    InOutBack,

    /// <summary>Elastic wind-up.</summary>
    InElastic,

    /// <summary>Elastic overshoot that rings down.</summary>
    OutElastic,

    /// <summary>Elastic at both ends.</summary>
    InOutElastic,

    /// <summary>Bounces at the start.</summary>
    InBounce,

    /// <summary>Bounces to rest at the end.</summary>
    OutBounce,

    /// <summary>Bounces at both ends.</summary>
    InOutBounce,

    /// <summary>Sine deceleration.</summary>
    OutSine,

    /// <summary>Sine acceleration then deceleration.</summary>
    InOutSine,

    /// <summary>Damped spring response with one visible overshoot.</summary>
    Spring,
}
