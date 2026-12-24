// <copyright file="WeatherEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// One scheduled event as a catalog writes it (<see cref="WeatherSchedule"/>).
/// </summary>
internal sealed record WeatherEntry
{
    /// <summary>Gets the event's id, such as <c>eruption</c>.</summary>
    public string? Event { get; init; }

    /// <summary>Gets when it starts, in seconds from the level's start or the wave's.</summary>
    public double At { get; init; }
}
