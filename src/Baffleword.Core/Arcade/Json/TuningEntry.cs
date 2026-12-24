// <copyright file="TuningEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The catalog's <c>tuning</c> section, as written in <c>arcade.json</c>.
/// </summary>
internal sealed record TuningEntry
{
    /// <summary>Gets the combo meter's tuning.</summary>
    public ComboEntry? Combo { get; init; }

    /// <summary>Gets Fever's tuning.</summary>
    public FeverEntry? Fever { get; init; }

    /// <summary>Gets how fast a slowed clock drains.</summary>
    public double SlowedClockRate { get; init; }

    /// <summary>Gets the arcade points per Tournament point.</summary>
    public int PointsPerTournamentPoint { get; init; }

    /// <summary>Gets the rarity bonus per tier squared.</summary>
    public int RarityPointsPerTierSquared { get; init; }

    /// <summary>Gets the tiles' tuning.</summary>
    public TileTuningEntry? Tiles { get; init; }

    /// <summary>Gets the weather's tuning.</summary>
    public WeatherTuningEntry? Weather { get; init; }
}
