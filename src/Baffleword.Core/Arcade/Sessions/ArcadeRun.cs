// <copyright file="ArcadeRun.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Globalization;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;

/// <summary>
/// A Level Run: a world's levels in order from the first. Each level is played as an
/// <see cref="ArcadeSession"/> on a seed derived from the run's (<see cref="ArcadeSeeds.LevelSeed"/>); a level that ends
/// below its target ends the run, and clearing the world's last level ends it as cleared. The shop sits between levels,
/// outside the run's rules.
/// </summary>
public sealed class ArcadeRun
{
    private readonly List<ArcadeLevelResult> _results = [];

    private ArcadeRun(ArcadeWorld world, BoardSeed seed, ArcadeTuning tuning)
    {
        World = world;
        Seed = seed;
        Tuning = tuning;
        LevelNumber = 1;
    }

    /// <summary>Gets the world.</summary>
    public ArcadeWorld World { get; }

    /// <summary>Gets the run's seed.</summary>
    public BoardSeed Seed { get; }

    /// <summary>Gets the tuning the run's levels play by.</summary>
    public ArcadeTuning Tuning { get; }

    /// <summary>Gets the number of the level being played, or the last one played once the run is over.</summary>
    public int LevelNumber { get; private set; }

    /// <summary>Gets the level being played.</summary>
    public ArcadeLevelDefinition Level => World.Levels[LevelNumber - 1];

    /// <summary>Gets the seed of the level being played.</summary>
    public BoardSeed LevelSeed => ArcadeSeeds.LevelSeed(Seed, LevelNumber);

    /// <summary>Gets the levels played so far, in order.</summary>
    public IReadOnlyList<ArcadeLevelResult> Results => _results;

    /// <summary>Gets how the run ended, or <see langword="null"/> while it goes on.</summary>
    public ArcadeRunOutcome? Outcome { get; private set; }

    /// <summary>Gets a value indicating whether the run has used its one Continue.</summary>
    public bool HasContinued { get; private set; }

    /// <summary>Gets a value indicating whether the failed level can be continued: the run's one Continue is unused.</summary>
    public bool CanContinue => Outcome == ArcadeRunOutcome.Failed && !HasContinued && _results.Count > 0;

    /// <summary>Gets a value indicating whether the run is over.</summary>
    public bool IsOver => Outcome is not null;

    /// <summary>Gets the run's score: every level's added up.</summary>
    public int TotalScore => int.CreateSaturating(_results.Sum(result => (long)result.Score));

    /// <summary>Gets the number of levels cleared.</summary>
    public int LevelsCleared => _results.Count(result => result.Cleared);

    /// <summary>
    /// Starts a run.
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="seed">The run's seed.</param>
    /// <param name="tuning">The tuning; the shipped catalog's when <see langword="null"/>.</param>
    /// <returns>The run, at its first level.</returns>
    /// <exception cref="ArgumentException">The world has no levels yet.</exception>
    public static ArcadeRun Start(ArcadeWorld world, BoardSeed seed, ArcadeTuning? tuning = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.IsPlayable
            ? new ArcadeRun(world, seed, tuning ?? ArcadeTuning.Shipped)
            : throw new ArgumentException($"The world '{world.Id}' has no levels to play yet.", nameof(world));
    }

    /// <summary>
    /// Starts the current level's session.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="solver">The solver.</param>
    /// <param name="modifiers">The tile modifiers; <see cref="ModifierCatalog.Default"/> when <see langword="null"/>.</param>
    /// <param name="charger">Where a Gem's consumable goes (see <see cref="ArcadeSession"/>).</param>
    /// <returns>The session.</returns>
    /// <exception cref="InvalidOperationException">The run is over.</exception>
    public ArcadeSession StartLevel(IDictionaryProvider dictionary, IBoardSolver solver, ModifierCatalog? modifiers = null, IConsumableCharger? charger = null)
    {
        EnsureRunning();
        return new ArcadeSession(ArcadeSessionRules.ForLevel(Level, Tuning), LevelSeed, dictionary, solver, modifiers, charger: charger);
    }

    /// <summary>
    /// Records the current level's finished session: its stars, and whether the run goes on to the next level.
    /// </summary>
    /// <param name="session">The current level's session, over.</param>
    /// <returns>The level's result.</returns>
    /// <exception cref="InvalidOperationException">The run is over, or the session is still being played.</exception>
    public ArcadeLevelResult CompleteLevel(ArcadeSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        EnsureRunning();
        if (!session.IsOver)
        {
            throw new InvalidOperationException("A level is complete only once its session is over.");
        }

        var result = new ArcadeLevelResult
        {
            WorldId = World.Id,
            Level = LevelNumber,
            Score = session.Score,
            Stars = StarsFor(session),
            WordsFound = session.Words.Count,
            LongestWord = session.LongestWord,
            BestComboHundredths = session.Combo.BestMultiplierHundredths,
            Fevers = session.Fever.Count,
            LettersUsed = session.LettersUsed,
            CoinsEarned = session.CoinsEarned,
            PlayTime = session.Timer.Elapsed,
            OvergrownShare = session.OvergrownShare,
            AshTiles = session.Board.Count(AshModifier.ModifierId),
            FloodAtItsHighest = session.IsFloodAtItsHighest,
            BossDefeated = session.Boss is { IsDefeated: true },
            ConsumablesUsed = session.ConsumablesUsed,
            Continued = session.Continued,
        };
        _results.Add(result);
        if (!result.Cleared)
        {
            Outcome = ArcadeRunOutcome.Failed;
        }
        else if (LevelNumber == World.Levels.Count)
        {
            Outcome = ArcadeRunOutcome.WorldCleared;
        }
        else
        {
            LevelNumber++;
        }

        return result;
    }

    /// <summary>
    /// Ends the run early: the player left it.
    /// </summary>
    public void Quit() => Outcome ??= ArcadeRunOutcome.Quit;

    /// <summary>
    /// Gets the record of the finished run: its levels added up.
    /// </summary>
    /// <param name="startedAtUtc">When the run started, in UTC.</param>
    /// <param name="finishedAtUtc">When it ended, in UTC.</param>
    /// <returns>The record.</returns>
    /// <exception cref="InvalidOperationException">The run is still going on.</exception>
    public ArcadeRunRecord ToRecord(DateTime startedAtUtc, DateTime finishedAtUtc)
    {
        if (Outcome is not { } outcome)
        {
            throw new InvalidOperationException("A run's record is written once the run is over.");
        }

        return new ArcadeRunRecord
        {
            Mode = ArcadeMode.LevelRun,
            WorldId = World.Id,
            Seed = Seed,
            Outcome = outcome,
            Score = TotalScore,
            LevelsCleared = LevelsCleared,
            LastLevel = LevelNumber,
            WordsFound = _results.Sum(result => result.WordsFound),
            LongestWord = _results.Select(result => result.LongestWord).Aggregate(string.Empty, (longest, word) => word.Length > longest.Length ? word : longest),
            BestComboHundredths = _results.Select(result => result.BestComboHundredths).DefaultIfEmpty(ArcadeLevelResult.NoCombo).Max(),
            Fevers = _results.Sum(result => result.Fevers),
            LettersUsed = ArcadeLetters.Of(_results.Select(result => result.LettersUsed)),
            PlayTime = _results.Aggregate(TimeSpan.Zero, (total, result) => total + result.PlayTime),
            StartedAtUtc = startedAtUtc,
            FinishedAtUtc = finishedAtUtc,
        };
    }

    /// <summary>
    /// Continues the failed level (the run's one Continue): its result is taken back, the run goes on, and the session
    /// resumes with the time given, the same board and the score kept.
    /// </summary>
    /// <param name="session">The failed level's session.</param>
    /// <param name="time">The time added (the Extra Life's).</param>
    /// <exception cref="InvalidOperationException">The run can't continue, or the session can't be revived.</exception>
    public void Continue(ArcadeSession session, TimeSpan time)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!CanContinue)
        {
            throw new InvalidOperationException("Only a failed level can be continued, once a run.");
        }

        session.Revive(time);
        _results.RemoveAt(_results.Count - 1);
        Outcome = null;
        HasContinued = true;
    }

    // A boss level's stars come from the time left when the boss is beaten (none when the clock ran out first); any
    // other level's from its score.
    private int StarsFor(ArcadeSession session)
    {
        if (Level.Boss is null)
        {
            return Level.StarsFor(session.Score);
        }

        return session.Boss is { IsDefeated: true } ? Math.Max(1, Level.StarsForTimeLeft(session.Timer.Remaining)) : 0;
    }

    private void EnsureRunning()
    {
        if (IsOver)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"The run is over ({Outcome}) at level {LevelNumber}."));
        }
    }
}
