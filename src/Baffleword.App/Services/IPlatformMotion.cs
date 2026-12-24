// <copyright file="IPlatformMotion.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// The operating system's own motion setting, which the game follows until the player chooses in Settings.
/// </summary>
public interface IPlatformMotion
{
    /// <summary>
    /// Tells whether the platform asks apps to reduce motion: Windows with its animation effects off, macOS with Reduce
    /// motion on, GNOME with its animations off.
    /// </summary>
    /// <returns><see langword="true"/> when the platform asks for reduced motion; <see langword="false"/> when it doesn't
    /// or can't say.</returns>
    bool PrefersReducedMotion();
}
