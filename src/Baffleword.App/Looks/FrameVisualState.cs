// <copyright file="FrameVisualState.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The interaction state a frame draws. Keyboard focus is separate: a focused frame also draws its focus ring.
/// </summary>
public enum FrameVisualState
{
    /// <summary>At rest.</summary>
    Normal,

    /// <summary>Under the pointer.</summary>
    Hover,

    /// <summary>Being pressed.</summary>
    Pressed,

    /// <summary>Not available.</summary>
    Disabled,

    /// <summary>
    /// Active, but what it offers can't be had now (an offer the player can't buy): the disabled art, or the normal art
    /// grayed without the fade, so the label the control keeps at full color still reads on it.
    /// </summary>
    Unavailable,
}
