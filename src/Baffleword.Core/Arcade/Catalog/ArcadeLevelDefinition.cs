// <copyright file="ArcadeLevelDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Models;

/// <summary>
/// One level of a world's Level Run: its board, its timer, the scores its three stars need (the
/// first star is the target) and the tile modifiers that appear on it.
/// </summary>
public sealed record ArcadeLevelDefinition
{
    /// <summary>The number of stars a level can give.</summary>
    public const int MaximumStars = 3;

    /// <summary>Gets the visitor scheduled for this stage, or null.</summary>
    public string? Visitor { get; init; }

    /// <summary>Gets a value indicating whether a helpful sloth can arrive during this encounter.</summary>
    public bool SlothAssist { get; init; }

    /// <summary>Gets the optional bonus goal for this stage.</summary>
    public ArcadeBoardGoalKind Goal { get; init; }

    /// <summary>Gets the level's number in its world, from 1.</summary>
    public required int Number { get; init; }

    /// <summary>Gets the board: its size, dice and minimum word length.</summary>
    public required GameMode Board { get; init; }

    /// <summary>Gets the level's timer.</summary>
    public required TimeSpan Timer { get; init; }

    /// <summary>
    /// Gets the scores for one, two and three stars, rising. The first is the level's target: a score below it fails
    /// the level and ends the run.
    /// </summary>
    public required IReadOnlyList<int> StarScores { get; init; }

    /// <summary>Gets the tile modifiers that appear on the level's new tiles.</summary>
    public IReadOnlyList<ModifierSpawn> Spawns { get; init; } = [];

    /// <summary>Gets the level's weather, in the order it starts.</summary>
    public IReadOnlyList<WeatherSchedule> Weather { get; init; } = [];

    /// <summary>
    /// Gets the fewest words a board must hold, counted by the solver, before the level accepts it: the opening deal and
    /// every cascade are rolled again (a few times at most) when they fall short, so the board never runs dry.
    /// </summary>
    public int MinimumWords { get; init; }

    /// <summary>
    /// Gets the boss a boss level brings (the world's last level), or <see langword="null"/>. A boss level's stars come
    /// from the time left when the boss is beaten (<see cref="StarTimes"/>), not from its score.
    /// </summary>
    public BossDefinition? Boss { get; init; }

    /// <summary>
    /// Gets a boss level's star times: the time left on its timer that earns one, two and three stars (from zero, rising);
    /// empty for any other level.
    /// </summary>
    public IReadOnlyList<TimeSpan> StarTimes { get; init; } = [];

    /// <summary>Gets the score the level needs: its one-star score.</summary>
    public int Target => StarScores.Count > 0 ? StarScores[0] : 0;

    /// <summary>
    /// Gets the stars a final score earns.
    /// </summary>
    /// <param name="score">The level's final score.</param>
    /// <returns>0 (the target was missed) to 3.</returns>
    public int StarsFor(int score) => StarScores.Count(threshold => score >= threshold);

    /// <summary>
    /// Gets the stars a beaten boss earns with the time left: one for any, more at each star time reached.
    /// </summary>
    /// <param name="left">The time left on the timer.</param>
    /// <returns>The stars, 1 to 3; 0 for a level without a boss.</returns>
    public int StarsForTimeLeft(TimeSpan left) => StarTimes.Count(threshold => left >= threshold);
}
