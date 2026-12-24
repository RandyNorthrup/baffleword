// <copyright file="ArcadeTuning.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Arcade's tuning numbers, read from the catalog's <c>tuning</c> section so that a
/// balance change is a data change: the combo meter, Fever, the slowed clock and the scale of a word's points. The
/// level timers, star scores, spawn tables and Endless rules sit beside it in the same catalog.
/// </summary>
public sealed record ArcadeTuning
{
    /// <summary>Gets the shipped tuning: the embedded catalog's.</summary>
    public static ArcadeTuning Shipped => ArcadeCatalog.Default.Tuning;

    /// <summary>Gets the combo meter's tuning.</summary>
    public required ComboTuning Combo { get; init; }

    /// <summary>Gets Fever's tuning.</summary>
    public required FeverTuning Fever { get; init; }

    /// <summary>Gets how fast a slowed clock drains, above 0 and below 1: 0.5 drains at half speed.</summary>
    public required double SlowedClockRate { get; init; }

    /// <summary>
    /// Gets the arcade points per point of the Tournament length table, so a word's base points keep the classic
    /// game's shape (×100 makes a three-letter word 100).
    /// </summary>
    public required int PointsPerTournamentPoint { get; init; }

    /// <summary>Gets the rarity bonus per letter: this many points times the letter's rarity tier squared.</summary>
    public required int RarityPointsPerTierSquared { get; init; }

    /// <summary>Gets the numbers the bonus and hazard tiles play by.</summary>
    public required TileTuning Tiles { get; init; }

    /// <summary>Gets the numbers the weather plays by.</summary>
    public required WeatherTuning Weather { get; init; }
}
