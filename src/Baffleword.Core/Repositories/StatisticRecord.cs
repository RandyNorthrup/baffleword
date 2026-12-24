// <copyright file="StatisticRecord.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Repositories;

using Baffleword.Core.Setup;

/// <summary>
/// One stored lifetime statistic: a value under a key, in one scope (play style, board and variants).
/// </summary>
/// <param name="Scope">The scope the statistic belongs to.</param>
/// <param name="Key">The statistic key, for example <c>TotalRoundsPlayed</c>.</param>
/// <param name="Value">The stored value, in invariant-culture text.</param>
public sealed record StatisticRecord(StatisticsScope Scope, string Key, string Value);
