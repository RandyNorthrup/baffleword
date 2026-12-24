// <copyright file="AchievementEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements.Json;

/// <summary>
/// The JSON shape of one achievement.
/// </summary>
internal sealed record AchievementEntry
{
    /// <summary>Gets the numeric storage ID.</summary>
    public int Id { get; init; }

    /// <summary>Gets the stable string key.</summary>
    public string? Key { get; init; }

    /// <summary>Gets the Steam achievement API name.</summary>
    public string? SteamApiName { get; init; }

    /// <summary>Gets the display name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the unlock condition text.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the <see cref="AchievementCategory"/> name.</summary>
    public string? Category { get; init; }

    /// <summary>Gets the <see cref="AchievementTier"/> name.</summary>
    public string? Tier { get; init; }

    /// <summary>Gets the tiered set the entry belongs to.</summary>
    public string? TierGroup { get; init; }

    /// <summary>Gets the extra content required within the feature.</summary>
    public string? Content { get; init; }

    /// <summary>Gets the <see cref="AchievementFeature"/> name.</summary>
    public string? Feature { get; init; }

    /// <summary>Gets a value indicating whether the achievement is secret.</summary>
    public bool Secret { get; init; }

    /// <summary>Gets the badge art slug.</summary>
    public string? Badge { get; init; }

    /// <summary>Gets the per-round condition.</summary>
    public RoundEntry? Round { get; init; }

    /// <summary>Gets the counter ID.</summary>
    public string? Counter { get; init; }

    /// <summary>Gets the counter target; 1 when absent.</summary>
    public long? Target { get; init; }
}
