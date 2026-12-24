// <copyright file="CounterStatistic.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

using Baffleword.Core.Models;

/// <summary>
/// The lifetime statistic a <see cref="CounterKind.Statistic"/> counter mirrors.
/// </summary>
public enum CounterStatistic
{
    /// <summary>
    /// <see cref="GameStatistics.TotalRoundsPlayed"/>.
    /// </summary>
    RoundsPlayed,

    /// <summary>
    /// <see cref="GameStatistics.TotalWordsFound"/>.
    /// </summary>
    WordsFound,
}
