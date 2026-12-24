// <copyright file="FxOverlayKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// The procedural (non-particle) visual an effect draws on its tiles or point.
/// </summary>
public enum FxOverlayKind
{
    /// <summary>No overlay.</summary>
    None,

    /// <summary>A glowing ring that pops out of the tile.</summary>
    SelectPop,

    /// <summary>A flash, outline and shimmer sweep over each accepted tile.</summary>
    AcceptFlash,

    /// <summary>A red outline that shakes its head over each rejected tile.</summary>
    RejectWiggle,

    /// <summary>A floating score label.</summary>
    ScoreText,

    /// <summary>A gold glow and shimmer disc around a point.</summary>
    AchievementGlow,

    /// <summary>A soft glow that breathes around a hinted tile, then fades; steady under reduced motion.</summary>
    HintGlow,
}
