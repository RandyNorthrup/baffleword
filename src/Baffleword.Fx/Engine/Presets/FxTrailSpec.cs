// <copyright file="FxTrailSpec.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// The selection-path glow trail, as data. Widths are in units of the tile edge length.
/// </summary>
public sealed record FxTrailSpec
{
    /// <summary>Gets the dark under-stroke color that keeps the trail readable over light and selected tiles.</summary>
    public SKColor OutlineColor { get; init; }

    /// <summary>Gets the soft outer glow color.</summary>
    public SKColor GlowColor { get; init; }

    /// <summary>Gets the trail body color.</summary>
    public SKColor BodyColor { get; init; }

    /// <summary>Gets the bright core color.</summary>
    public SKColor CoreColor { get; init; } = SKColors.White;

    /// <summary>Gets the tint the trail fades to when its word is accepted.</summary>
    public SKColor AcceptColor { get; init; }

    /// <summary>Gets the tint the trail fades to when its word is rejected.</summary>
    public SKColor RejectColor { get; init; }

    /// <summary>Gets the under-stroke width in units.</summary>
    public float OutlineWidth { get; init; } = 0.2f;

    /// <summary>Gets the glow width in units.</summary>
    public float GlowWidth { get; init; } = 0.42f;

    /// <summary>Gets the body width in units.</summary>
    public float BodyWidth { get; init; } = 0.12f;

    /// <summary>Gets the core width in units.</summary>
    public float CoreWidth { get; init; } = 0.045f;

    /// <summary>Gets the radius of the node dot drawn on each path point, in units.</summary>
    public float NodeRadius { get; init; } = 0.075f;

    /// <summary>Gets how long the trail takes to fade after the path is released.</summary>
    public float FadeSeconds { get; init; } = 0.35f;

    /// <summary>Gets how long the head takes to slide to a newly selected tile.</summary>
    public float HeadSlideSeconds { get; init; } = 0.09f;

    /// <summary>Gets the number of light pulses traveling along the trail.</summary>
    public int PulseCount { get; init; } = 2;

    /// <summary>Gets the pulse speed in units per second.</summary>
    public float PulseSpeed { get; init; } = 4.5f;

    /// <summary>Gets the particles emitted continuously at the trail head, if any.</summary>
    public FxEmitterSpec? HeadEmitter { get; init; }

    /// <summary>Gets the head emission rate in particles per second, before quality scaling.</summary>
    public float HeadEmitRate { get; init; } = 30f;

    /// <summary>
    /// Gets how long a ghost trail (a hint) takes to reach each next tile as it draws itself; reduced motion shows the
    /// whole path at once. The selection trail ignores it.
    /// </summary>
    public float RevealStepSeconds { get; init; } = 0.12f;

    /// <summary>
    /// Gets how long a ghost trail stays fully drawn before it fades on its own. The selection trail ignores it.
    /// </summary>
    public float HoldSeconds { get; init; } = 1.2f;
}
