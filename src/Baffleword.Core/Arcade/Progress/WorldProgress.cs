// <copyright file="WorldProgress.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Which Arcade worlds the player has reached, and their stars: worlds unlock with the total stars earned anywhere in
/// the Level Run, so a world is reached once that total meets its
/// <see cref="ArcadeWorld.StarsToUnlock"/>.
/// </summary>
public sealed record WorldProgress
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WorldProgress"/> class.
    /// </summary>
    /// <param name="worlds">Each world's standing, in world order.</param>
    public WorldProgress(IReadOnlyList<WorldStanding> worlds)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        Worlds = worlds;
        TotalStars = worlds.Sum(world => world.Stars);
    }

    /// <summary>Gets each world's standing, in world order.</summary>
    public IReadOnlyList<WorldStanding> Worlds { get; }

    /// <summary>Gets the stars earned in every world.</summary>
    public int TotalStars { get; }

    /// <summary>Gets the number of distinct cleared campaign levels.</summary>
    public int LevelsCleared => Worlds.Sum(standing => standing.LevelsCleared);

    /// <summary>Gets the total playable campaign levels.</summary>
    public int Levels => Worlds.Sum(standing => standing.World.Levels.Count);

    /// <summary>Gets a value indicating whether the complete twelve-world campaign is cleared.</summary>
    public bool CampaignComplete => Worlds.Count >= 12 && Worlds.All(standing => standing.World.IsPlayable && standing.LevelsCleared == standing.World.Levels.Count);

    /// <summary>Gets the ids of the worlds reached, in world order.</summary>
    public IReadOnlyList<string> ReachedWorldIds => [.. Worlds.Where(world => world.IsReached).Select(world => world.World.Id)];

    /// <summary>
    /// Gets progress in which every world is reached and nothing is earned: for previews and screens shown before
    /// progress has loaded.
    /// </summary>
    /// <param name="worlds">The worlds.</param>
    /// <returns>The progress.</returns>
    public static WorldProgress AllReached(IEnumerable<ArcadeWorld> worlds)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        return new WorldProgress([.. worlds.Select(world => new WorldStanding(world, IsReached: true, Stars: 0, LevelsCleared: 0))]);
    }

    /// <summary>
    /// Gets a value indicating whether the player has reached a world.
    /// </summary>
    /// <param name="worldId">The world's id.</param>
    /// <returns><see langword="true"/> when the world is reached; <see langword="false"/> for an unknown id.</returns>
    public bool IsReached(string worldId) => Find(worldId)?.IsReached == true;

    /// <summary>
    /// Finds a world's standing.
    /// </summary>
    /// <param name="worldId">The world's id.</param>
    /// <returns>The standing, or <see langword="null"/> for an unknown id.</returns>
    public WorldStanding? Find(string worldId) =>
        Worlds.FirstOrDefault(world => string.Equals(world.World.Id, worldId, StringComparison.Ordinal));
}
