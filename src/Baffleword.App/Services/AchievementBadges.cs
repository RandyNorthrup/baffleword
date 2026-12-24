// <copyright file="AchievementBadges.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using System.Globalization;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;

/// <summary>
/// Maps achievements to their badge art in <c>Assets/Achievements</c>. Each catalog definition names its
/// badge by slug (<c>ach_&lt;id&gt;[_b|_s|_g|_p].png</c>, the tier frame is part of the image); the
/// original 26 achievements keep <c>ach_01.png</c>–<c>ach_26.png</c>.
/// </summary>
public static class AchievementBadges
{
    /// <summary>
    /// The asset folder that holds the badge art.
    /// </summary>
    public const string AssetFolder = "avares://Baffleword/Assets/Achievements/";

    /// <summary>
    /// The badge file name shown for every locked achievement that is not secret.
    /// </summary>
    public const string LockedBadgeFile = "badge_locked.png";

    /// <summary>
    /// The badge file name shown for a secret achievement until it unlocks.
    /// </summary>
    public const string SecretLockedBadgeFile = "ach_secret-locked.png";

    /// <summary>
    /// Gets the badge shown for every locked achievement that is not secret.
    /// </summary>
    public static Uri LockedBadgeUri { get; } = new(AssetFolder + LockedBadgeFile);

    /// <summary>
    /// Gets the shared badge shown for a secret achievement until it unlocks.
    /// </summary>
    public static Uri SecretLockedBadgeUri { get; } = new(AssetFolder + SecretLockedBadgeFile);

    /// <summary>
    /// Gets the badge art for one of the original achievement Ids, which are keyed by number.
    /// </summary>
    /// <param name="achievementId">The achievement Id (1 or greater).</param>
    /// <returns>The badge URI, for example <c>avares://Baffleword/Assets/Achievements/ach_07.png</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="achievementId"/> is less than 1.</exception>
    public static Uri GetBadgeUri(int achievementId)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(achievementId, 1);
        return new Uri(AssetFolder + "ach_" + achievementId.ToString("00", CultureInfo.InvariantCulture) + ".png");
    }

    /// <summary>
    /// Gets the badge art for a catalog definition.
    /// </summary>
    /// <param name="definition">The definition.</param>
    /// <returns>The badge URI, for example <c>avares://Baffleword/Assets/Achievements/ach_ice.icebreaker_g.png</c>.</returns>
    public static Uri GetBadgeUri(AchievementDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new Uri(AssetFolder + GetBadgeFileName(definition));
    }

    /// <summary>
    /// Gets the badge file name for a catalog definition.
    /// </summary>
    /// <param name="definition">The definition.</param>
    /// <returns>The file name, for example <c>ach_ice.icebreaker_g.png</c>.</returns>
    public static string GetBadgeFileName(AchievementDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.BadgeSlug + ".png";
    }

    /// <summary>
    /// Gets the achievement's own badge art, regardless of its lock state.
    /// </summary>
    /// <param name="achievement">The achievement.</param>
    /// <returns>The badge URI, or <see cref="LockedBadgeUri"/> when the achievement has no art.</returns>
    public static Uri GetOwnBadgeUri(Achievement achievement)
    {
        ArgumentNullException.ThrowIfNull(achievement);
        if (achievement.Definition is { } definition)
        {
            return GetBadgeUri(definition);
        }

        return achievement.Id >= 1 ? GetBadgeUri(achievement.Id) : LockedBadgeUri;
    }

    /// <summary>
    /// Gets the badge to display for an achievement: its own art when unlocked (or when
    /// <paramref name="ignoreLockState"/> is set); otherwise the shared secret badge for a secret
    /// achievement and the locked badge for any other.
    /// </summary>
    /// <param name="achievement">The achievement.</param>
    /// <param name="ignoreLockState">Whether to show the achievement's own art even while it is locked.</param>
    /// <returns>The badge URI.</returns>
    public static Uri GetDisplayBadgeUri(Achievement achievement, bool ignoreLockState = false)
    {
        ArgumentNullException.ThrowIfNull(achievement);
        if (achievement.IsUnlocked || ignoreLockState)
        {
            return GetOwnBadgeUri(achievement);
        }

        return achievement.IsSecret ? SecretLockedBadgeUri : LockedBadgeUri;
    }
}
