// <copyright file="InMemorySettingsRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests;

using Baffleword.Core.Repositories;

/// <summary>
/// A settings store kept in a dictionary, standing in for the SQLite settings table.
/// </summary>
internal sealed class InMemorySettingsRepository : ISettingsRepository
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

    public Task<string?> GetAsync(string key) => Task.FromResult(Values.TryGetValue(key, out string? value) ? value : null);

    public Task SetAsync(string key, string value)
    {
        Values[key] = value;
        return Task.CompletedTask;
    }
}
