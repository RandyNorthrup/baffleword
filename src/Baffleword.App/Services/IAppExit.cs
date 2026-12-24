// <copyright file="IAppExit.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// Leaves the game from the title's Quit button.
/// </summary>
public interface IAppExit
{
    /// <summary>
    /// Saves the window's state, then exits through the application lifetime.
    /// </summary>
    /// <returns>A task that completes once the exit has been requested.</returns>
    Task ExitAsync();
}
