// <copyright file="AchievementCardViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.Core.Achievements;
using Baffleword.Core.Models;

/// <summary>
/// One achievement card on the Achievements screen: what the card shows for the achievement's current
/// state. A secret achievement shows "???" and no progress until it unlocks.
/// </summary>
public sealed class AchievementCardViewModel
{
    /// <summary>
    /// The name shown for a secret achievement until it unlocks.
    /// </summary>
    public const string HiddenName = "???";

    /// <summary>
    /// The description shown for a secret achievement until it unlocks.
    /// </summary>
    public const string HiddenDescription = "Secret achievement. Keep playing to reveal it.";

    /// <summary>
    /// Initializes a new instance of the <see cref="AchievementCardViewModel"/> class.
    /// </summary>
    /// <param name="achievement">The achievement.</param>
    /// <param name="progress">Its progress towards the target.</param>
    /// <param name="culture">The culture for the progress numbers.</param>
    public AchievementCardViewModel(Achievement achievement, AchievementProgress progress, IFormatProvider? culture)
    {
        Achievement = achievement ?? throw new ArgumentNullException(nameof(achievement));
        Progress = progress;
        ProgressText = progress.ToDisplayText(culture);
    }

    /// <summary>
    /// Gets the achievement (its badge art is chosen from its state).
    /// </summary>
    public Achievement Achievement { get; }

    /// <summary>
    /// Gets the achievement's progress towards its target.
    /// </summary>
    public AchievementProgress Progress { get; }

    /// <summary>
    /// Gets a value indicating whether the achievement is unlocked.
    /// </summary>
    public bool IsUnlocked => Achievement.IsUnlocked;

    /// <summary>
    /// Gets when the achievement was unlocked (UTC), if it is.
    /// </summary>
    public DateTime? UnlockedAt => Achievement.UnlockedAt;

    /// <summary>
    /// Gets a value indicating whether the card hides a locked secret achievement.
    /// </summary>
    public bool IsHidden => Achievement.IsSecret && !Achievement.IsUnlocked;

    /// <summary>
    /// Gets the name to show: the real name, or "???" for a hidden secret.
    /// </summary>
    public string Name => IsHidden ? HiddenName : Achievement.Name;

    /// <summary>
    /// Gets the description to show: the unlock condition, or a hint for a hidden secret.
    /// </summary>
    public string Description => IsHidden ? HiddenDescription : Achievement.Description;

    /// <summary>
    /// Gets the category the card is listed under, or <see langword="null"/> when the achievement has no definition.
    /// </summary>
    public AchievementCategory? Category => Achievement.Definition?.Category;

    /// <summary>
    /// Gets the tier frame of the achievement.
    /// </summary>
    public AchievementTier Tier => Achievement.Definition?.Tier ?? AchievementTier.None;

    /// <summary>
    /// Gets a value indicating whether the card shows a progress bar: a locked, visible counter achievement.
    /// </summary>
    public bool ShowsProgress => !IsUnlocked && !IsHidden && Progress.HasProgress;

    /// <summary>
    /// Gets a value indicating whether the card shows the plain "Locked" label instead of a progress bar.
    /// </summary>
    public bool ShowsLockedLabel => !IsUnlocked && !ShowsProgress;

    /// <summary>
    /// Gets the progress bar value.
    /// </summary>
    public double ProgressValue => Progress.Shown;

    /// <summary>
    /// Gets the progress bar maximum.
    /// </summary>
    public double ProgressMaximum => Math.Max(1, Progress.Target);

    /// <summary>
    /// Gets the progress text, for example "37/50"; empty when there is no progress bar.
    /// </summary>
    public string ProgressText { get; }
}
