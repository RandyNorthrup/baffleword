// <copyright file="ScoreText.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// One running floating score label.
/// </summary>
internal struct ScoreText
{
    /// <summary>The label text.</summary>
    public string Text;

    /// <summary>The starting center.</summary>
    public SKPoint Origin;

    /// <summary>The font size in device-independent pixels.</summary>
    public float FontSize;

    /// <summary>The world time at which it pops.</summary>
    public double Start;

    /// <summary>The duration in seconds.</summary>
    public float Duration;

    /// <summary>How far it rises, in device-independent pixels.</summary>
    public float Rise;

    /// <summary>The fill color.</summary>
    public SKColor Fill;

    /// <summary>The outline color.</summary>
    public SKColor Outline;

    /// <summary>The scale-in curve, already adjusted for the policy.</summary>
    public EaseKind Curve;

    /// <summary>Whether the label may overshoot, squash and stretch.</summary>
    public bool AllowsOvershoot;

    /// <summary>The squash-and-stretch spring.</summary>
    public SquashStretch Squash;
}
