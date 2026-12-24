// <copyright file="WeatherTuning.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The numbers the weather plays by, from the catalog's <c>tuning.weather</c> section: how far ahead every event is
/// announced, and each event's length and strength.
/// </summary>
public sealed record WeatherTuning
{
    /// <summary>Gets how long before it starts every event is announced.</summary>
    public required TimeSpan AnnounceLead { get; init; }

    /// <summary>Gets how long Golden Hour lasts.</summary>
    public required TimeSpan GoldenHourTime { get; init; }

    /// <summary>Gets the chance a new tile is a Coin during Golden Hour.</summary>
    public required double GoldenHourCoinChance { get; init; }

    /// <summary>Gets how long a Blizzard lasts.</summary>
    public required TimeSpan BlizzardTime { get; init; }

    /// <summary>Gets how often a Blizzard freezes a plain tile.</summary>
    public required TimeSpan BlizzardFrostInterval { get; init; }

    /// <summary>Gets how long an Eruption throws its lava bombs over.</summary>
    public required TimeSpan EruptionTime { get; init; }

    /// <summary>Gets the lava bombs an Eruption throws.</summary>
    public required int EruptionBombs { get; init; }

    /// <summary>Gets how long a Thunderstorm strikes over.</summary>
    public required TimeSpan ThunderstormTime { get; init; }

    /// <summary>Gets the fewest strikes a Thunderstorm makes.</summary>
    public required int ThunderstormFewestStrikes { get; init; }

    /// <summary>Gets the most strikes a Thunderstorm makes.</summary>
    public required int ThunderstormMostStrikes { get; init; }

    /// <summary>Gets how long a Wind Gust takes to turn its row or column, tile by tile.</summary>
    public required TimeSpan WindGustTime { get; init; }

    /// <summary>Gets how long a Flood rises for.</summary>
    public required TimeSpan FloodTime { get; init; }

    /// <summary>Gets how often the water rises a row during a Flood.</summary>
    public required TimeSpan FloodRiseInterval { get; init; }

    /// <summary>Gets how long ahead a board turn is announced (longer than the weather's: the player plans for it).</summary>
    public required TimeSpan BoardTurnLead { get; init; }

    /// <summary>Gets how long a board turn plays once it starts (the turn on screen).</summary>
    public required TimeSpan BoardTurnTime { get; init; }

    /// <summary>
    /// Gets how long ahead an event of a kind is announced: <see cref="BoardTurnLead"/> for a board turn, else
    /// <see cref="AnnounceLead"/>.
    /// </summary>
    /// <param name="kind">The event.</param>
    /// <returns>The lead.</returns>
    public TimeSpan LeadOf(WeatherKind kind) => kind == WeatherKind.BoardTurn ? BoardTurnLead : AnnounceLead;

    /// <summary>
    /// Gets how long an event of a kind plays once it starts.
    /// </summary>
    /// <param name="kind">The event.</param>
    /// <returns>Its length.</returns>
    public TimeSpan LengthOf(WeatherKind kind) => kind switch
    {
        WeatherKind.GoldenHour => GoldenHourTime,
        WeatherKind.Blizzard => BlizzardTime,
        WeatherKind.Eruption => EruptionTime,
        WeatherKind.Thunderstorm => ThunderstormTime,
        WeatherKind.WindGust => WindGustTime,
        WeatherKind.Flood => FloodTime,
        WeatherKind.BoardTurn => BoardTurnTime,
        WeatherKind.Aurora => TimeSpan.FromSeconds(10),
        WeatherKind.Rainbow => TimeSpan.FromSeconds(7),
        WeatherKind.Earthquake or WeatherKind.Tornado => TimeSpan.FromSeconds(5),
        WeatherKind.Heatwave => TimeSpan.FromSeconds(12),
        WeatherKind.PowerSurge => TimeSpan.FromSeconds(3),
        WeatherKind.Overclock or WeatherKind.Monsoon => TimeSpan.FromSeconds(9),
        WeatherKind.Sandstorm or WeatherKind.Eclipse or WeatherKind.MeteorShower or WeatherKind.Riptide or WeatherKind.Fireworks => TimeSpan.FromSeconds(6),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown weather."),
    };
}
