// <copyright file="WeatherPhase.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Where an event stands, as a tick reports it.
/// </summary>
public enum WeatherPhase
{
    /// <summary>The event is announced: it starts in <see cref="WeatherTuning.AnnounceLead"/>.</summary>
    Announced,

    /// <summary>The event starts.</summary>
    Started,

    /// <summary>The event ends.</summary>
    Ended,
}
