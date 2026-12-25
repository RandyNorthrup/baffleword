// <copyright file="ArcadeProgressService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The game's <see cref="IArcadeProgressService"/>: it measures the saved level progress against the
/// <see cref="ArcadeCatalog"/> (records of levels the catalog no longer has are left out) and saves levels and runs
/// through the repository. Saving a level or a run returns the achievement counter events it made
/// (<see cref="ArcadeEvents"/>), for the caller to pass to the achievement service.
/// </summary>
public sealed class ArcadeProgressService : IArcadeProgressService
{
    private readonly IArcadeProgressRepository _repository;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeProgressService"/> class.
    /// </summary>
    /// <param name="catalog">The worlds and levels.</param>
    /// <param name="repository">Where progress is saved.</param>
    /// <param name="timeProvider">The clock levels are saved with; <see cref="TimeProvider.System"/> by default.</param>
    public ArcadeProgressService(ArcadeCatalog catalog, IArcadeProgressRepository repository, TimeProvider? timeProvider = null)
    {
        Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public event EventHandler? ProgressChanged;

    /// <inheritdoc/>
    public ArcadeCatalog Catalog { get; }

    /// <inheritdoc/>
    public IReadOnlyList<ArcadeWorld> Worlds => Catalog.Worlds;

    /// <summary>
    /// Measures saved level progress against the worlds.
    /// </summary>
    /// <param name="worlds">The worlds, in order.</param>
    /// <param name="levels">The saved level records.</param>
    /// <returns>Where the player stands in each world.</returns>
    public static WorldProgress Measure(IReadOnlyList<ArcadeWorld> worlds, IEnumerable<ArcadeLevelRecord> levels)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        ArgumentNullException.ThrowIfNull(levels);
        ILookup<string, ArcadeLevelRecord> byWorld = levels.ToLookup(record => record.WorldId, StringComparer.Ordinal);
        List<(ArcadeWorld World, int Stars, int Cleared)> earned = [
            .. worlds.Select(world =>
            {
                ArcadeLevelRecord[] known = [.. byWorld[world.Id].Where(record => record.Level >= 1 && record.Level <= world.Levels.Count)];
                return (world, known.Sum(record => Math.Clamp(record.BestStars, 0, ArcadeLevelDefinition.MaximumStars)), known.Count(record => record.Clears > 0));
            })
        ];
        int total = earned.Sum(world => world.Stars);
        return new WorldProgress([.. earned.Select(world => new WorldStanding(world.World, total >= world.World.StarsToUnlock, world.Stars, world.Cleared))]);
    }

    /// <inheritdoc/>
    public async Task<WorldProgress> GetWorldProgressAsync()
    {
        IReadOnlyList<ArcadeLevelRecord> levels = await _repository.GetLevelsAsync().ConfigureAwait(false);
        return Measure(Worlds, levels);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ArcadeLevelRecord>> GetLevelsAsync(string worldId)
    {
        ArgumentNullException.ThrowIfNull(worldId);
        IReadOnlyList<ArcadeLevelRecord> levels = await _repository.GetLevelsAsync().ConfigureAwait(false);
        return [.. levels.Where(record => string.Equals(record.WorldId, worldId, StringComparison.Ordinal)).OrderBy(record => record.Level)];
    }

    /// <inheritdoc/>
    /// <exception cref="KeyNotFoundException">The catalog has no world with the result's world id.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The world has no level with the result's number.</exception>
    public async Task<ArcadeLevelSaved> RecordLevelAsync(ArcadeLevelResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        int arcadeLevel = Catalog.ArcadeLevelNumber(result.WorldId, result.Level);
        WorldProgress before = await GetWorldProgressAsync().ConfigureAwait(false);
        ArcadeLevelRecord record = await _repository.RecordLevelAsync(result, _timeProvider.GetUtcNow().UtcDateTime).ConfigureAwait(false);
        WorldProgress after = await GetWorldProgressAsync().ConfigureAwait(false);
        ProgressChanged?.Invoke(this, EventArgs.Empty);
        return new ArcadeLevelSaved(record, after, [.. ArcadeEvents.ForLevel(result, arcadeLevel, Catalog.Tuning.Tiles), .. ArcadeEvents.ForProgress(before, after)]);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ArcadeCounterEvent>> RecordRunAsync(ArcadeRunRecord run)
    {
        ArgumentNullException.ThrowIfNull(run);
        await _repository.RecordRunAsync(run).ConfigureAwait(false);
        return ArcadeEvents.ForRun(run);
    }

    /// <inheritdoc/>
    public Task<ArcadeBests> GetBestsAsync() => _repository.GetBestsAsync();

    /// <inheritdoc/>
    public Task<IReadOnlyList<ArcadeRunRecord>> GetWeeklyScoresAsync(string weekId) => _repository.GetWeeklyScoresAsync(weekId);
}
