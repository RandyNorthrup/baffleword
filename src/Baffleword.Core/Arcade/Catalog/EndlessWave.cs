// <copyright file="EndlessWave.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The spawn table Endless switches to from a wave on. Before the first such wave Endless spawns from its own table.
/// </summary>
/// <param name="FromWave">The wave the table starts with, from 2.</param>
/// <param name="Spawns">The tile modifiers that appear from that wave on.</param>
public sealed record EndlessWave(int FromWave, IReadOnlyList<ModifierSpawn> Spawns)
{
    /// <summary>Gets the weather the wave brings, its times from the wave's start.</summary>
    public IReadOnlyList<WeatherSchedule> Weather { get; init; } = [];
}
