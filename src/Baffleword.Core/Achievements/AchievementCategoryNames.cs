// <copyright file="AchievementCategoryNames.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// Display names of the achievement categories, used as section headers.
/// </summary>
public static class AchievementCategoryNames
{
    /// <summary>
    /// Gets the section header for a category.
    /// </summary>
    /// <param name="category">The category.</param>
    /// <returns>The display name, for example "Word Hunting".</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="category"/> is not a defined category.</exception>
    public static string GetDisplayName(AchievementCategory category) => category switch
    {
        AchievementCategory.Milestones => "Milestones",
        AchievementCategory.WordHunting => "Word Hunting",
        AchievementCategory.Scoring => "Scoring",
        AchievementCategory.Boards => "Bigger Boards",
        AchievementCategory.Modes => "Modes",
        AchievementCategory.Arcade => "Arcade",
        AchievementCategory.Worlds => "Worlds and Bosses",
        AchievementCategory.Mechanics => "Mechanics",
        AchievementCategory.Combo => "Combo and Fever",
        AchievementCategory.Spells => "Spells",
        AchievementCategory.Creatures => "Creatures",
        AchievementCategory.Economy => "Economy and Collection",
        AchievementCategory.Secret => "Secret",
        AchievementCategory.Math => "Math",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown achievement category."),
    };
}
