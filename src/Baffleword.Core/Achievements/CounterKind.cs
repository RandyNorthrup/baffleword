// <copyright file="CounterKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// How a lifetime progress counter changes.
/// </summary>
public enum CounterKind
{
    /// <summary>
    /// Mirrors a lifetime statistic (for example rounds played). It is set from the statistics at the
    /// end of every round, so achievements on it keep the exact meaning of the statistic.
    /// </summary>
    Statistic,

    /// <summary>
    /// A running total: each reported event adds its amount (for example ice layers thawed).
    /// </summary>
    Total,

    /// <summary>
    /// A high-water mark: it keeps the best value ever reported (for example the longest Daily streak).
    /// </summary>
    Best,
}
