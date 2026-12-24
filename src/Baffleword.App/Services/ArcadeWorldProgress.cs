// <copyright file="ArcadeWorldProgress.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using System.Collections.Immutable;
using Avalonia.Threading;
using Baffleword.Core.Arcade;
using Microsoft.Extensions.Logging;

/// <summary>
/// The title screen's world progress, from the Arcade's saved progress: a world is reached once the stars earned in
/// the Level Run meet its unlock. The title asks by look id (<c>verdant-meadow</c>), which the
/// Arcade catalog gives each world (<see cref="ArcadeWorld.LookId"/>). It takes the place of an earlier stand-in,
/// <see cref="AllWorldsReached"/>, so a new player sees the title's stand-ins until they reach each world.
/// </summary>
/// <remarks>
/// Until <see cref="TryRefreshAsync"/> first reads the saved progress, only the worlds open from the start count as
/// reached (Verdant Meadow); start-up reads it before the title shows. After that, every saved level reads it again,
/// and <see cref="Changed"/> is raised on the UI thread whenever the reached worlds change.
/// </remarks>
public sealed class ArcadeWorldProgress : IWorldProgress, IDisposable
{
    private readonly Core.Arcade.IWorldProgress _progress;
    private readonly ILogger<ArcadeWorldProgress> _logger;
    private readonly Action<Action> _post;
    private readonly IPlayerJournalStore? _journal;
    private readonly IArcadeRelicStore? _styleRelics;
    private readonly Core.Services.IAchievementService? _awards;
    private readonly Core.Repositories.IAchievementRepository? _badges;
    private ImmutableHashSet<string> _mastered = ImmutableHashSet<string>.Empty;
    private int _level = 1;
    private int _generation;
    private ImmutableHashSet<string> _reached;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeWorldProgress"/> class.
    /// </summary>
    /// <param name="progress">The Arcade's world progress.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="post">Runs an action on the UI thread; Avalonia's dispatcher when <see langword="null"/>.</param>
    /// <param name="journal">Player experience for alternate cosmetic unlocks.</param>
    /// <param name="awards">Permanent style achievement progress.</param>
    /// <param name="badges">Saved badges.</param>
    /// <param name="relics">Crafted trail ownership.</param>
    public ArcadeWorldProgress(Core.Arcade.IWorldProgress progress, ILogger<ArcadeWorldProgress> logger, Action<Action>? post = null, IPlayerJournalStore? journal = null, Core.Services.IAchievementService? awards = null, Core.Repositories.IAchievementRepository? badges = null, IArcadeRelicStore? relics = null)
    {
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _post = post ?? (action => Dispatcher.UIThread.Post(action));
        Worlds = [.. progress.Worlds.Select(world => world.LookId)];
        _reached = ReachedLookIds(ArcadeProgressService.Measure(progress.Worlds, []));
        _progress.ProgressChanged += OnProgressChanged;
        _journal = journal;
        _awards = awards;
        _badges = badges;
        _styleRelics = relics;
        _styleRelics?.Crafted += OnProgressChanged;

        _journal?.Changed += OnProgressChanged;
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public IReadOnlyList<string> Worlds { get; }

    /// <inheritdoc/>
    public int PlayerLevel => Volatile.Read(ref _level);

    /// <inheritdoc/>
    public bool HasMastered(string worldId) => Volatile.Read(ref _mastered).Contains(worldId);

    /// <inheritdoc/>
    public bool HasReached(string worldId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldId);
        return Volatile.Read(ref _reached).Contains(worldId);
    }

    /// <summary>
    /// Reads the saved progress again, and raises <see cref="Changed"/> on the UI thread when the reached worlds
    /// changed. A failure to read is logged, and the worlds reached so far stand.
    /// </summary>
    /// <returns><see langword="true"/> when the progress was read.</returns>
    public async Task<bool> TryRefreshAsync()
    {
        int generation = Interlocked.Increment(ref _generation);
        int level = PlayerLevel;
        WorldProgress progress;
        try
        {
            progress = await _progress.GetWorldProgressAsync().ConfigureAwait(false);
            if (_journal is not null)
            {
                level = (await _journal.ReadAsync(DateOnly.FromDateTime(DateTime.Now)).ConfigureAwait(false)).Level;
            }

            if (_awards is not null && _badges is not null)
            {
                int crafted = _styleRelics is null ? 0 : (await _styleRelics.InventoryAsync().ConfigureAwait(false)).Owned.Count;
                foreach (var badge in _awards.RecordBest("cosmetics.unlocked", ArcadeCosmetic.EarnedCount(progress, level) + crafted))
                {
                    await _badges.SaveAsync(badge).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning(ex, "The Arcade's world progress could not be read for the title screen");
            }

            return false;
        }

        if (generation != Volatile.Read(ref _generation))
        {
            return true;
        }

        ImmutableHashSet<string> mastered = progress.Worlds.Where(w => w.MaximumStars > 0 && w.Stars == w.MaximumStars).Select(w => w.World.LookId).ToImmutableHashSet(StringComparer.Ordinal);
        bool masteryChanged = !Interlocked.Exchange(ref _mastered, mastered).SetEquals(mastered);
        bool levelChanged = Interlocked.Exchange(ref _level, level) != level;
        ImmutableHashSet<string> reached = ReachedLookIds(progress);
        ImmutableHashSet<string> before = Interlocked.Exchange(ref _reached, reached);
        if (masteryChanged || levelChanged || !before.SetEquals(reached))
        {
            _post(() => Changed?.Invoke(this, EventArgs.Empty));
        }

        return true;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _progress.ProgressChanged -= OnProgressChanged;
        _styleRelics?.Crafted -= OnProgressChanged;

        _journal?.Changed -= OnProgressChanged;
    }

    private static ImmutableHashSet<string> ReachedLookIds(WorldProgress progress) =>
        progress.Worlds.Where(world => world.IsReached).Select(world => world.World.LookId).ToImmutableHashSet(StringComparer.Ordinal);

    private void OnProgressChanged(object? sender, EventArgs e) => _ = TryRefreshAsync();
}
