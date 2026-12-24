// <copyright file="DisplayMode.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// How the game's window takes the screen.
/// </summary>
public enum DisplayMode
{
    /// <summary>
    /// Borderless fullscreen over the whole screen: the default on first run.
    /// </summary>
    Fullscreen,

    /// <summary>
    /// A window the player can move and resize, restored where they left it.
    /// </summary>
    Windowed,

    /// <summary>
    /// A window that fills the screen's work area, beside the taskbar or dock.
    /// </summary>
    Maximised,
}
