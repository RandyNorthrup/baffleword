// <copyright file="EndlessDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Models;

/// <summary>
/// The rules of Endless: one living board, a timer that starts at <see cref="StartTime"/> and never
/// holds more than <see cref="MaximumTime"/>, valid words that add time (longer words more), and waves of rising
/// intensity: every <see cref="WaveLength"/> the timer drains <see cref="DrainPerWave"/> faster, up to
/// <see cref="MaximumDrain"/> times normal speed.
/// </summary>
public sealed record EndlessDefinition
{
    /// <summary>Gets the first wave of the repeating regional course, or zero for a fixed final wave.</summary>
    public int CycleFrom { get; init; }

    /// <summary>Gets a value indicating whether the Endless board receives roaming visitors.</summary>
    public bool RoamingVisitors { get; init; }

    /// <summary>Gets the board.</summary>
    public required GameMode Board { get; init; }

    /// <summary>Gets the time on the clock at the start.</summary>
    public required TimeSpan StartTime { get; init; }

    /// <summary>Gets the most time the clock can hold.</summary>
    public required TimeSpan MaximumTime { get; init; }

    /// <summary>Gets the time words add, by length, shortest first.</summary>
    public required IReadOnlyList<WordTimeBonus> TimeForWords { get; init; }

    /// <summary>Gets the play time each wave lasts.</summary>
    public required TimeSpan WaveLength { get; init; }

    /// <summary>Gets how much faster the timer drains with each new wave: 0.15 is 15% of normal speed more.</summary>
    public required double DrainPerWave { get; init; }

    /// <summary>Gets the fastest the timer ever drains, as a multiple of normal speed; at least 1.</summary>
    public required double MaximumDrain { get; init; }

    /// <summary>Gets the tile modifiers that appear on new tiles.</summary>
    public IReadOnlyList<ModifierSpawn> Spawns { get; init; } = [];

    /// <summary>
    /// Gets the spawn tables of the later waves, by the wave each starts with, rising; empty when every wave spawns from
    /// <see cref="Spawns"/>.
    /// </summary>
    public IReadOnlyList<EndlessWave> Waves { get; init; } = [];

    /// <summary>Gets the fewest words a board must hold (see <see cref="ArcadeLevelDefinition.MinimumWords"/>).</summary>
    public int MinimumWords { get; init; }
}
