// <copyright file="WeatherTuningEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The catalog's <c>tuning.weather</c> section as written (<see cref="WeatherTuning"/>).
/// </summary>
internal sealed record WeatherTuningEntry
{
    /// <summary>Gets how long before it starts every event is announced (seconds).</summary>
    public double AnnounceSeconds { get; init; }

    /// <summary>Gets how long Golden Hour lasts (seconds).</summary>
    public double GoldenHourSeconds { get; init; }

    /// <summary>Gets the chance a new tile is a Coin during Golden Hour.</summary>
    public double GoldenHourCoinChance { get; init; }

    /// <summary>Gets how long a Blizzard lasts (seconds).</summary>
    public double BlizzardSeconds { get; init; }

    /// <summary>Gets how often a Blizzard freezes a plain tile (seconds).</summary>
    public double BlizzardFrostSeconds { get; init; }

    /// <summary>Gets how long an Eruption throws its lava bombs over (seconds).</summary>
    public double EruptionSeconds { get; init; }

    /// <summary>Gets the lava bombs an Eruption throws.</summary>
    public int EruptionBombs { get; init; }

    /// <summary>Gets how long a Thunderstorm strikes over (seconds).</summary>
    public double ThunderstormSeconds { get; init; }

    /// <summary>Gets the fewest strikes a Thunderstorm makes.</summary>
    public int ThunderstormFewestStrikes { get; init; }

    /// <summary>Gets the most strikes a Thunderstorm makes.</summary>
    public int ThunderstormMostStrikes { get; init; }

    /// <summary>Gets how long a Wind Gust takes to turn its row or column, tile by tile (seconds).</summary>
    public double WindGustSeconds { get; init; }

    /// <summary>Gets how long a Flood rises for (seconds).</summary>
    public double FloodSeconds { get; init; }

    /// <summary>Gets how often the water rises a row during a Flood (seconds).</summary>
    public double FloodRiseSeconds { get; init; }

    /// <summary>Gets how long ahead a board turn is announced (seconds).</summary>
    public double TurnAnnounceSeconds { get; init; }

    /// <summary>Gets how long a board turn plays once it starts (seconds).</summary>
    public double BoardTurnSeconds { get; init; }
}
