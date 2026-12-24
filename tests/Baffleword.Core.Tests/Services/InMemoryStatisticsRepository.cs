// <copyright file="InMemoryStatisticsRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Services;

using Baffleword.Core.Repositories;
using Baffleword.Core.Setup;

/// <summary>
/// An in-memory <see cref="IStatisticsRepository"/>: statistics by scope and key, with every write recorded.
/// </summary>
internal sealed class InMemoryStatisticsRepository : IStatisticsRepository
{
    private readonly Dictionary<(StatisticsScope Scope, string Key), string> _values = [];

    public List<(StatisticsScope Scope, string Key, string Value)> Writes { get; } = [];

    public void Seed(StatisticsScope scope, string key, string value) => _values[(scope, key)] = value;

    public string? Value(StatisticsScope scope, string key) => _values.GetValueOrDefault((scope, key));

    public Task<IReadOnlyList<StatisticRecord>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<StatisticRecord>>([.. _values.Select(pair => new StatisticRecord(pair.Key.Scope, pair.Key.Key, pair.Value))]);

    public Task<IReadOnlyDictionary<string, string>> GetAsync(StatisticsScope scope) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(
            _values.Where(pair => pair.Key.Scope == scope).ToDictionary(pair => pair.Key.Key, pair => pair.Value, StringComparer.Ordinal));

    public Task SetAsync(StatisticsScope scope, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach ((string key, string value) in values)
        {
            _values[(scope, key)] = value;
            Writes.Add((scope, key, value));
        }

        return Task.CompletedTask;
    }
}
