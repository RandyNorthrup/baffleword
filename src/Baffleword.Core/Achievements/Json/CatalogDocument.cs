// <copyright file="CatalogDocument.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements.Json;

/// <summary>
/// The JSON shape of <c>achievements.json</c>. Enumerations are strings here so that a bad value
/// becomes a readable validation error instead of a parse failure.
/// </summary>
internal sealed record CatalogDocument
{
    /// <summary>Gets the file format version.</summary>
    public int SchemaVersion { get; init; }

    /// <summary>Gets badge slugs that ship without an achievement yet (kept, not orphaned).</summary>
    public IReadOnlyList<string>? ReservedBadges { get; init; }

    /// <summary>Gets the lifetime progress counters.</summary>
    public IReadOnlyList<CounterEntry>? Counters { get; init; }

    /// <summary>Gets the achievements, one entry per unlockable tier.</summary>
    public IReadOnlyList<AchievementEntry>? Achievements { get; init; }
}
