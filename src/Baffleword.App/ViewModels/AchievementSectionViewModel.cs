// <copyright file="AchievementSectionViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.Core.Achievements;

/// <summary>
/// One category section on the Achievements screen: a header and its cards.
/// </summary>
public sealed class AchievementSectionViewModel
{
    /// <summary>
    /// The header of the section for achievements without a category.
    /// </summary>
    public const string UncategorizedTitle = "Other";

    /// <summary>
    /// Initializes a new instance of the <see cref="AchievementSectionViewModel"/> class.
    /// </summary>
    /// <param name="category">The category, or <see langword="null"/> for achievements without one.</param>
    /// <param name="achievements">The section's cards, in display order.</param>
    public AchievementSectionViewModel(AchievementCategory? category, IReadOnlyList<AchievementCardViewModel> achievements)
    {
        ArgumentNullException.ThrowIfNull(achievements);
        Category = category;
        Achievements = achievements;
        Title = category is { } known ? AchievementCategoryNames.GetDisplayName(known) : UncategorizedTitle;
        UnlockedCount = achievements.Count(a => a.IsUnlocked);
        Summary = string.Format(CultureInfo.CurrentCulture, "{0} of {1} unlocked", UnlockedCount, achievements.Count);
    }

    /// <summary>
    /// Gets the category, or <see langword="null"/> for achievements without one.
    /// </summary>
    public AchievementCategory? Category { get; }

    /// <summary>
    /// Gets the section header, for example "Word Hunting".
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets how many of the section's achievements are unlocked.
    /// </summary>
    public int UnlockedCount { get; }

    /// <summary>
    /// Gets the summary under the header, for example "3 of 11 unlocked".
    /// </summary>
    public string Summary { get; }

    /// <summary>
    /// Gets the section's cards.
    /// </summary>
    public IReadOnlyList<AchievementCardViewModel> Achievements { get; }
}
