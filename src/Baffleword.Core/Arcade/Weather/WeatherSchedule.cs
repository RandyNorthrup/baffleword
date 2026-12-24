// <copyright file="WeatherSchedule.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// An event a level or an Endless wave brings, and when.
/// </summary>
/// <param name="Kind">The event.</param>
/// <param name="At">When it starts, from the level's start or the wave's; it is announced
/// <see cref="WeatherTuning.AnnounceLead"/> before.</param>
public sealed record WeatherSchedule(WeatherKind Kind, TimeSpan At);
