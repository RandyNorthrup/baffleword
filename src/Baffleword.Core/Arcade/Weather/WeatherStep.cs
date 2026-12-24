// <copyright file="WeatherStep.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What the weather did over one step of play time (<see cref="WeatherDirector.Advance"/>).
/// </summary>
/// <param name="Notices">The events announced, started and ended, in order.</param>
/// <param name="Effects">The changes they made, in order.</param>
public sealed record WeatherStep(IReadOnlyList<WeatherNotice> Notices, IReadOnlyList<WeatherEffect> Effects);
