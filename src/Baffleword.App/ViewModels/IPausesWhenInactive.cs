// <copyright file="IPausesWhenInactive.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// A screen with a clock that must not run while the player is away: the window tells it when it deactivates or is
/// minimized (Alt+Tab, a notification, the taskbar), and when it is active again.
/// </summary>
public interface IPausesWhenInactive
{
    /// <summary>
    /// Pauses a timed round in play, with its pause overlay, so it waits for Resume. Untimed rounds, a round already
    /// paused or held by a prompt, and a round not in play are left as they are.
    /// </summary>
    /// <returns><see langword="true"/> when the round paused.</returns>
    bool PauseWhenInactive();

    /// <summary>
    /// The window is active again. A pause asked for before the round played, still waiting to apply, is dropped; a
    /// round already paused stays paused until Resume.
    /// </summary>
    void WindowActivated()
    {
    }
}
