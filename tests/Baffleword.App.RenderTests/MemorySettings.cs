// <copyright file="MemorySettings.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Collections.Concurrent;
using Baffleword.Core.Repositories;

/// <summary>
/// Settings kept in memory, for the look service the render tests share.
/// </summary>
internal sealed class MemorySettings : ISettingsRepository
{
    private readonly ConcurrentDictionary<string, string> _values = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public Task<string?> GetAsync(string key) => Task.FromResult(_values.TryGetValue(key, out string? value) ? value : null);

    /// <inheritdoc/>
    public Task SetAsync(string key, string value)
    {
        _values[key] = value;
        return Task.CompletedTask;
    }
}
