// <copyright file="CounterEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements.Json;

/// <summary>
/// The JSON shape of one progress counter.
/// </summary>
internal sealed record CounterEntry
{
    /// <summary>Gets the counter ID.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the <see cref="CounterKind"/> name.</summary>
    public string? Kind { get; init; }

    /// <summary>Gets the <see cref="AchievementFeature"/> name.</summary>
    public string? Feature { get; init; }

    /// <summary>Gets the <see cref="CounterStatistic"/> name, for a statistic counter.</summary>
    public string? Statistic { get; init; }

    /// <summary>Gets the Steam stat API name.</summary>
    public string? SteamStat { get; init; }
}
