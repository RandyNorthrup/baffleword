// <copyright file="IArcadeProgressService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Arcade's progress: everything <see cref="IWorldProgress"/> tells, plus each level's best result, the bests over
/// every run, and saving levels and runs as they finish.
/// </summary>
public interface IArcadeProgressService : IWorldProgress
{
    /// <summary>Gets the catalog the progress is measured against.</summary>
    ArcadeCatalog Catalog { get; }

    /// <summary>
    /// Reads a world's level progress.
    /// </summary>
    /// <param name="worldId">The world's id.</param>
    /// <returns>One record per level played, in level order.</returns>
    Task<IReadOnlyList<ArcadeLevelRecord>> GetLevelsAsync(string worldId);

    /// <summary>
    /// Saves a played level and raises <see cref="IWorldProgress.ProgressChanged"/>.
    /// </summary>
    /// <param name="result">The level's result.</param>
    /// <returns>
    /// The level's progress after the save, where the player stands then, and the achievement counter events the level
    /// made (<see cref="ArcadeEvents.ForLevel"/> and <see cref="ArcadeEvents.ForProgress"/>).
    /// </returns>
    Task<ArcadeLevelSaved> RecordLevelAsync(ArcadeLevelResult result);

    /// <summary>
    /// Saves a finished run.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <returns>The achievement counter events the run made (<see cref="ArcadeEvents.ForRun"/>).</returns>
    Task<IReadOnlyList<ArcadeCounterEvent>> RecordRunAsync(ArcadeRunRecord run);

    /// <summary>
    /// Reads the bests over every saved run.
    /// </summary>
    /// <returns>The bests.</returns>
    Task<ArcadeBests> GetBestsAsync();

    /// <summary>Gets this week's local ranked scores, best first.</summary>
    /// <param name="weekId">The weekly course identifier.</param>
    /// <returns>Up to ten completed or failed attempts.</returns>
    Task<IReadOnlyList<ArcadeRunRecord>> GetWeeklyScoresAsync(string weekId);
}
