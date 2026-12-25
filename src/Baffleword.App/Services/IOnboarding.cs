// <copyright file="IOnboarding.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Setup;

/// <summary>
/// First-run onboarding: the tracing tutorial on the first Play (replayable from How to Play and Settings) and the
/// Arcade primer before the first run, each shown once and remembered in the settings.
/// </summary>
public interface IOnboarding
{
    /// <summary>
    /// Gets the round the tutorial leads into, or <see langword="null"/> when it was replayed.
    /// </summary>
    GameSetup? PendingRound { get; }

    /// <summary>
    /// Gets where the tutorial goes when it ends.
    /// </summary>
    TutorialReturn ReturnTo { get; }

    /// <summary>
    /// Tells whether the player still needs the tracing tutorial.
    /// </summary>
    /// <returns><see langword="true"/> until it has been finished or skipped once.</returns>
    Task<bool> NeedsTracingAsync();

    /// <summary>
    /// Remembers that the player has had the tracing tutorial.
    /// </summary>
    /// <returns>A task.</returns>
    Task MarkTracingSeenAsync();

    /// <summary>
    /// Tells whether the player still needs the Arcade primer.
    /// </summary>
    /// <returns><see langword="true"/> until it has been seen once.</returns>
    Task<bool> NeedsArcadePrimerAsync();

    /// <summary>
    /// Remembers that the player has seen the Arcade primer.
    /// </summary>
    /// <returns>A task.</returns>
    Task MarkArcadePrimerSeenAsync();

    /// <summary>
    /// Says what the tutorial about to open leads into.
    /// </summary>
    /// <param name="round">The round it leads into, or <see langword="null"/> for a replay.</param>
    /// <param name="returnTo">Where it goes when it ends.</param>
    void Request(GameSetup? round, TutorialReturn returnTo);
}
