// <copyright file="IStatisticsRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Repositories;

using Baffleword.Core.Setup;

/// <summary>
/// Repository for lifetime statistics, kept per <see cref="StatisticsScope"/> (play style, board and variants).
/// </summary>
public interface IStatisticsRepository
{
    /// <summary>
    /// Gets every stored statistic, in every scope.
    /// </summary>
    /// <returns>The statistics.</returns>
    Task<IReadOnlyList<StatisticRecord>> GetAllAsync();

    /// <summary>
    /// Gets the statistics of one scope.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <returns>The scope's values by key; empty when nothing has been stored for it.</returns>
    Task<IReadOnlyDictionary<string, string>> GetAsync(StatisticsScope scope);

    /// <summary>
    /// Stores statistics of one scope together: all of them are written, or none are.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="values">The values by key; other keys of the scope are left as they are.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task SetAsync(StatisticsScope scope, IReadOnlyDictionary<string, string> values);
}
