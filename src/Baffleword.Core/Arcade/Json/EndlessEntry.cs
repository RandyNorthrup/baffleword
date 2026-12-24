// <copyright file="EndlessEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The JSON shape of the Endless rules.
/// </summary>
internal sealed record EndlessEntry
{
    /// <summary>Gets the first wave of the repeating regional course, or zero for a fixed final wave.</summary>
    public int CycleFrom { get; init; }

    /// <summary>Gets a value indicating whether the Endless board receives roaming visitors.</summary>
    public bool RoamingVisitors { get; init; }

    /// <summary>Gets the board's name.</summary>
    public string? Board { get; init; }

    /// <summary>Gets the starting time in seconds.</summary>
    public double StartSeconds { get; init; }

    /// <summary>Gets the most time the clock holds, in seconds.</summary>
    public double MaximumSeconds { get; init; }

    /// <summary>Gets the time words add, by length.</summary>
    public IReadOnlyList<WordTimeEntry>? SecondsForWords { get; init; }

    /// <summary>Gets each wave's length in seconds.</summary>
    public double WaveSeconds { get; init; }

    /// <summary>Gets the drain added per wave.</summary>
    public double DrainPerWave { get; init; }

    /// <summary>Gets the fastest drain.</summary>
    public double MaximumDrain { get; init; }

    /// <summary>Gets the fewest words a board must hold.</summary>
    public int MinimumWords { get; init; }

    /// <summary>Gets the tile modifiers that appear.</summary>
    public IReadOnlyList<SpawnEntry>? Spawns { get; init; }

    /// <summary>Gets the spawn tables of the later waves.</summary>
    public IReadOnlyList<EndlessWaveEntry>? Waves { get; init; }
}
