// <copyright file="IErrorBanner.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// The game's one error surface: a themed banner at the top of the window that says, in a short sentence, that a start
/// or a load failed. It never blocks the screen under it; it goes when the player dismisses it or after a few seconds.
/// </summary>
public interface IErrorBanner
{
    /// <summary>
    /// Shows a message, replacing any shown.
    /// </summary>
    /// <param name="message">The message: one short sentence for the player, never an exception.</param>
    void Show(string message);
}
