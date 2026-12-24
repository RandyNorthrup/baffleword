// <copyright file="FrameArt.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// Which picture a frame draws: its normal art, the art a state ships, or the tint of the normal art that stands in
/// for a state without art (see <see cref="FrameSkin.Choose"/>).
/// </summary>
public enum FrameArt
{
    /// <summary>The normal art.</summary>
    Normal,

    /// <summary>The hover art.</summary>
    Hover,

    /// <summary>The pressed art.</summary>
    Pressed,

    /// <summary>The disabled art.</summary>
    Disabled,

    /// <summary>The focused art.</summary>
    Focus,

    /// <summary>The normal art, brightened.</summary>
    HoverTint,

    /// <summary>The normal art, darkened.</summary>
    PressedTint,

    /// <summary>The normal art, grayed and faded.</summary>
    DisabledTint,

    /// <summary>The normal art, grayed but not faded.</summary>
    UnavailableTint,
}
