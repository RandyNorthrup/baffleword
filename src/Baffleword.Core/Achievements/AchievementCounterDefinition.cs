// <copyright file="AchievementCounterDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

using Baffleword.Core.Models;

/// <summary>
/// A persisted lifetime progress counter that counter-based achievements unlock on.
/// </summary>
/// <param name="Id">The stable counter ID, also its row ID in the progress store (for example "ice.layers-thawed").</param>
/// <param name="Kind">How the counter changes.</param>
/// <param name="Feature">The feature that feeds the counter; events for an unavailable feature are ignored.</param>
/// <param name="Statistic">The mirrored statistic, for a <see cref="CounterKind.Statistic"/> counter.</param>
/// <param name="SteamStatName">The Steam stat API name for progress display, or <see langword="null"/> when no achievement shows progress on it.</param>
public sealed record AchievementCounterDefinition(
    string Id,
    CounterKind Kind,
    AchievementFeature Feature,
    CounterStatistic? Statistic = null,
    string? SteamStatName = null)
{
    /// <summary>
    /// Reads the mirrored statistic from lifetime statistics.
    /// </summary>
    /// <param name="statistics">The lifetime statistics.</param>
    /// <returns>The statistic's value, or <see langword="null"/> if this is not a statistic counter.</returns>
    public long? ReadStatistic(GameStatistics statistics)
    {
        ArgumentNullException.ThrowIfNull(statistics);
        return Statistic switch
        {
            CounterStatistic.RoundsPlayed => statistics.TotalRoundsPlayed,
            CounterStatistic.WordsFound => statistics.TotalWordsFound,
            _ => null,
        };
    }
}
