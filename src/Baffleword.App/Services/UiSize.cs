// <copyright file="UiSize.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// The player's UI size: the scale every screen is laid out at.
/// </summary>
public enum UiSize
{
    /// <summary>
    /// Follows the window: its height over 800, from 1.0 to 4.0.
    /// </summary>
    Auto,

    /// <summary>
    /// 100%: every screen at its designed size.
    /// </summary>
    Percent100,

    /// <summary>
    /// 125%.
    /// </summary>
    Percent125,

    /// <summary>
    /// 150%.
    /// </summary>
    Percent150,
}
