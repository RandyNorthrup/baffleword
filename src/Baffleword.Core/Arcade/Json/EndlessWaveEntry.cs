// <copyright file="EndlessWaveEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// One of Endless's later waves, as written: the wave its table starts with and the table.
/// </summary>
internal sealed record EndlessWaveEntry
{
    /// <summary>Gets the wave the table starts with.</summary>
    public int From { get; init; }

    /// <summary>Gets the tile modifiers that appear from that wave on.</summary>
    public IReadOnlyList<SpawnEntry>? Spawns { get; init; }

    /// <summary>Gets the weather the wave brings.</summary>
    public IReadOnlyList<WeatherEntry>? Weather { get; init; }
}
