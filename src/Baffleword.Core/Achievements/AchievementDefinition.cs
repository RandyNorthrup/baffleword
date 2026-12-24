// <copyright file="AchievementDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// One unlockable achievement from the catalog. Each tier of a tiered set is its own definition with
/// its own key, target and badge.
/// </summary>
/// <remarks>
/// An achievement unlocks either on a per-round <see cref="Round"/> condition, checked when a round
/// ends, or when its lifetime <see cref="Counter"/> reaches <see cref="Target"/>.
/// </remarks>
public sealed record AchievementDefinition
{
    /// <summary>
    /// Gets the numeric ID the achievement is stored under. The 26 original achievements keep IDs 1–26.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Gets the stable string key, for example "core.first-words" or "ice.icebreaker.gold".
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the Steam achievement API name, for example "ACH_CORE_FIRST_WORDS".
    /// </summary>
    public required string SteamApiName { get; init; }

    /// <summary>
    /// Gets the display name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the unlock condition as shown to the player.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// Gets the section the achievement is listed under.
    /// </summary>
    public required AchievementCategory Category { get; init; }

    /// <summary>
    /// Gets the frame tier; <see cref="AchievementTier.None"/> for a single achievement.
    /// </summary>
    public AchievementTier Tier { get; init; }

    /// <summary>
    /// Gets the tiered set this tier belongs to (for example "ice.icebreaker"), or <see langword="null"/> for a single achievement.
    /// </summary>
    public string? TierGroup { get; init; }

    /// <summary>
    /// Gets the feature the achievement needs.
    /// </summary>
    public required AchievementFeature RequiredFeature { get; init; }

    /// <summary>Gets the specific content needed within a mode, when that content ships separately.</summary>
    public AchievementFeature? Content { get; init; }

    /// <summary>
    /// Gets a value indicating whether the achievement is hidden ("???") until it unlocks.
    /// </summary>
    public bool IsSecret { get; init; }

    /// <summary>
    /// Gets the badge art slug: the asset file name without ".png", for example "ach_ice.icebreaker_g".
    /// </summary>
    public required string BadgeSlug { get; init; }

    /// <summary>
    /// Gets the per-round unlock condition, or <see langword="null"/> for a counter achievement.
    /// </summary>
    public RoundCondition? Round { get; init; }

    /// <summary>
    /// Gets the ID of the lifetime counter the achievement unlocks on, or <see langword="null"/> for a round achievement.
    /// </summary>
    public string? Counter { get; init; }

    /// <summary>
    /// Gets the counter value that unlocks the achievement; 1 for a one-shot.
    /// </summary>
    public long Target { get; init; } = 1;

    /// <summary>
    /// Gets a value indicating whether the achievement shows a progress bar: it counts towards a target above 1.
    /// </summary>
    public bool ShowsProgress => Counter is not null && Target > 1;

    /// <summary>Checks whether the game offers everything needed to earn this achievement.</summary>
    /// <param name="features">The available modes and content.</param>
    /// <returns>Whether the achievement can be earned.</returns>
    public bool IsAvailable(IFeatureAvailability features)
    {
        ArgumentNullException.ThrowIfNull(features);
        return features.IsAvailable(RequiredFeature) && (Content is null || features.IsAvailable(Content.Value));
    }
}
