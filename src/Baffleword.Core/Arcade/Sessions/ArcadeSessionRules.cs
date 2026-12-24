// <copyright file="ArcadeSessionRules.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Models;

/// <summary>
/// The rules one arcade session plays by: a Level Run level's (<see cref="ForLevel"/>) or Endless's
/// (<see cref="ForEndless"/>).
/// </summary>
public sealed record ArcadeSessionRules
{
    /// <summary>Gets the first wave of the repeating regional course, or zero for a fixed final wave.</summary>
    public int CycleFrom { get; init; }

    /// <summary>Gets the visitor scheduled for this stage, or null.</summary>
    public string? Visitor { get; init; }

    /// <summary>Gets a value indicating whether a helpful sloth can arrive during this encounter.</summary>
    public bool SlothAssist { get; init; }

    /// <summary>Gets the optional bonus goal for this stage.</summary>
    public ArcadeBoardGoalKind Goal { get; init; }

    /// <summary>Gets the mode.</summary>
    public required ArcadeMode Mode { get; init; }

    /// <summary>Gets the board.</summary>
    public required GameMode Board { get; init; }

    /// <summary>Gets the time on the clock at the start.</summary>
    public required TimeSpan StartTime { get; init; }

    /// <summary>Gets the most time the clock can hold; <see langword="null"/> for no limit.</summary>
    public TimeSpan? MaximumTime { get; init; }

    /// <summary>Gets the time valid words add, by length; empty when words add none (a level).</summary>
    public IReadOnlyList<WordTimeBonus> TimeForWords { get; init; } = [];

    /// <summary>Gets how long each Endless wave lasts; <see langword="null"/> for no waves (a level).</summary>
    public TimeSpan? WaveLength { get; init; }

    /// <summary>Gets how much faster the clock drains with each wave.</summary>
    public double DrainPerWave { get; init; }

    /// <summary>Gets the fastest the clock drains.</summary>
    public double MaximumDrain { get; init; } = 1.0;

    /// <summary>Gets the tile modifiers that appear on new tiles.</summary>
    public IReadOnlyList<ModifierSpawn> Spawns { get; init; } = [];

    /// <summary>
    /// Gets the spawn tables Endless switches to from later waves on (<see cref="EndlessDefinition.Waves"/>); empty when
    /// every wave spawns from <see cref="Spawns"/>.
    /// </summary>
    public IReadOnlyList<EndlessWave> WaveSpawns { get; init; } = [];

    /// <summary>Gets a level's weather, its times from the level's start (an Endless run's comes with its waves).</summary>
    public IReadOnlyList<WeatherSchedule> Weather { get; init; } = [];

    /// <summary>Gets the fewest words a board must hold.</summary>
    public int MinimumWords { get; init; }

    /// <summary>Gets the tuning numbers: the combo meter, Fever, the slowed clock and the points' scale.</summary>
    public ArcadeTuning Tuning { get; init; } = ArcadeTuning.Shipped;

    /// <summary>Gets the boss a boss level brings, or <see langword="null"/>.</summary>
    public BossDefinition? Boss { get; init; }

    /// <summary>Gets the fewest letters a word needs: the board's official minimum.</summary>
    public int MinimumWordLength => GameModeConfig.ForMode(Board).MinWordLength;

    /// <summary>
    /// Gets the rules of a Level Run level.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="tuning">The tuning; the shipped catalog's when <see langword="null"/>.</param>
    /// <returns>The rules: the level's board, timer and modifiers, and no time for words.</returns>
    public static ArcadeSessionRules ForLevel(ArcadeLevelDefinition level, ArcadeTuning? tuning = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        return new ArcadeSessionRules
        {
            Mode = ArcadeMode.LevelRun,
            Board = level.Board,
            StartTime = level.Timer,
            Spawns = level.Spawns,
            Weather = level.Weather,
            MinimumWords = level.MinimumWords,
            Boss = level.Boss,
            Goal = level.Goal,
            Visitor = level.Visitor,
            SlothAssist = level.SlothAssist,
            Tuning = tuning ?? ArcadeTuning.Shipped,
        };
    }

    /// <summary>
    /// Gets the rules of Endless.
    /// </summary>
    /// <param name="endless">The Endless definition.</param>
    /// <param name="tuning">The tuning; the shipped catalog's when <see langword="null"/>.</param>
    /// <returns>The rules.</returns>
    public static ArcadeSessionRules ForEndless(EndlessDefinition endless, ArcadeTuning? tuning = null)
    {
        ArgumentNullException.ThrowIfNull(endless);
        return new ArcadeSessionRules
        {
            Mode = ArcadeMode.Endless,
            CycleFrom = endless.CycleFrom,
            Visitor = endless.RoamingVisitors ? "roaming" : null,
            Board = endless.Board,
            StartTime = endless.StartTime,
            MaximumTime = endless.MaximumTime,
            TimeForWords = endless.TimeForWords,
            WaveLength = endless.WaveLength,
            DrainPerWave = endless.DrainPerWave,
            MaximumDrain = endless.MaximumDrain,
            Spawns = endless.Spawns,
            WaveSpawns = endless.Waves,
            MinimumWords = endless.MinimumWords,
            Tuning = tuning ?? ArcadeTuning.Shipped,
        };
    }

    /// <summary>
    /// Gets the time a valid word of a length adds.
    /// </summary>
    /// <param name="wordLength">The word's letters.</param>
    /// <returns>The time of the longest entry no longer than the word; zero when none is.</returns>
    public TimeSpan TimeFor(int wordLength) =>
        TimeForWords.LastOrDefault(entry => entry.Length <= wordLength)?.Time ?? TimeSpan.Zero;

    /// <summary>
    /// Gets how fast the clock drains in a wave.
    /// </summary>
    /// <param name="wave">The wave, from 1.</param>
    /// <returns>1 in the first wave, then <see cref="DrainPerWave"/> more each wave, at most <see cref="MaximumDrain"/>.</returns>
    public double DrainFor(int wave) => Math.Min(MaximumDrain, 1.0 + (DrainPerWave * Math.Max(0, wave - 1)));

    /// <summary>
    /// Gets the spawn table of a wave: the latest of <see cref="WaveSpawns"/> that has started, else <see cref="Spawns"/>.
    /// </summary>
    /// <param name="wave">The wave, from 1.</param>
    /// <returns>The modifiers that appear on new tiles during that wave.</returns>
    public IReadOnlyList<ModifierSpawn> SpawnsFor(int wave) =>
        WaveSpawns.LastOrDefault(table => table.FromWave <= TableWave(wave))?.Spawns ?? Spawns;

    /// <summary>
    /// Gets the weather an Endless wave brings, its times from the wave's start: its own table's, or the last table's
    /// before it, so a later wave keeps bringing the weather of the last one that set it; none for a level.
    /// </summary>
    /// <param name="wave">The wave, from 1.</param>
    /// <returns>The weather.</returns>
    public IReadOnlyList<WeatherSchedule> WeatherFor(int wave) =>
        WaveSpawns.LastOrDefault(table => table.FromWave <= TableWave(wave))?.Weather ?? [];

    private int TableWave(int wave)
    {
        if (CycleFrom <= 0 || wave < CycleFrom || WaveSpawns.Count == 0 || WaveSpawns[^1].FromWave < CycleFrom)
        {
            return wave;
        }

        return CycleFrom + ((wave - CycleFrom) % (WaveSpawns[^1].FromWave - CycleFrom + 1));
    }
}
