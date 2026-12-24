// <copyright file="IWorldProgress.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// Which Arcade worlds the player has reached. The title screen asks it which spots show their world's easter-egg prop
/// (a reached world) and which still show their everyday stand-in, and the look service which worlds' scenes the
/// Casual scapes offer; both follow <see cref="Changed"/>, so they grow as the player progresses. World ids use the
/// look-id form: <c>verdant-meadow</c>, <c>glacier-peaks</c>, <c>ember-caldera</c>, <c>storm-coast</c>,
/// <c>shifting-sands</c>, <c>clockwork-foundry</c>, <c>arcane-library</c>, <c>starfall-void</c>, <c>neon-arcade</c> and
/// <c>emerald-jungle</c>.
/// </summary>
/// <remarks>
/// The game registers <see cref="ArcadeWorldProgress"/>, the Arcade's saved progress, which raises
/// <see cref="Changed"/> when a world is reached. <see cref="AllWorldsReached"/>, where every world is reached, serves
/// previews and tests.
/// </remarks>
public interface IWorldProgress
{
    /// <summary>
    /// Raised on the UI thread when a world is reached (or progress is reset).
    /// </summary>
    event EventHandler? Changed;

    /// <summary>
    /// Gets every world the Arcade has, reached or not, by look id, in world order.
    /// </summary>
    IReadOnlyList<string> Worlds { get; }

    /// <summary>Gets the player's experience level.</summary>
    int PlayerLevel => 1;

    /// <summary>
    /// Gets whether the player has reached a world.
    /// </summary>
    /// <param name="worldId">The world's id.</param>
    /// <returns><see langword="true"/> when the world has been reached.</returns>
    bool HasReached(string worldId);

    /// <summary>Checks for every star in a world.</summary>
    /// <param name="worldId">World look id.</param>
    /// <returns>Whether its gold mastery finish is available.</returns>
    bool HasMastered(string worldId) => false;
}
