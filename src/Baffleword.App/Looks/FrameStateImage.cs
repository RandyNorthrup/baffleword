// <copyright file="FrameStateImage.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The optional state art a frame may ship. A state without its own art falls back to a tint of the normal art
/// (brighter for hover, darker for pressed, faded and grayed for disabled); focus always draws a ring on top.
/// </summary>
public enum FrameStateImage
{
    /// <summary>The hover art.</summary>
    Hover,

    /// <summary>The pressed art.</summary>
    Pressed,

    /// <summary>The disabled art.</summary>
    Disabled,

    /// <summary>The focused art, drawn under the focus ring.</summary>
    Focus,
}
