// <copyright file="ThemePreference.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// The player's color theme choice.
/// </summary>
public enum ThemePreference
{
    /// <summary>
    /// Follow the operating system's light or dark setting.
    /// </summary>
    System,

    /// <summary>
    /// Always use the light theme.
    /// </summary>
    Light,

    /// <summary>
    /// Always use the dark theme.
    /// </summary>
    Dark,
}
