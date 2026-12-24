// <copyright file="AchievementProgress.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// How far a counter achievement is towards its target, for display. The default value means "no progress to show".
/// </summary>
/// <param name="Current">The counter's current value.</param>
/// <param name="Target">The value that unlocks the achievement; 0 when there is no progress to show.</param>
public readonly record struct AchievementProgress(long Current, long Target)
{
    /// <summary>
    /// Gets the progress of an achievement that shows none: a round achievement or a one-shot.
    /// </summary>
    public static AchievementProgress None => default;

    /// <summary>
    /// Gets a value indicating whether there is a progress bar to show (the target is above 1).
    /// </summary>
    public bool HasProgress => Target > 1;

    /// <summary>
    /// Gets the current value capped to the target and never negative, as the bar shows it.
    /// </summary>
    public long Shown => Math.Clamp(Current, 0, Math.Max(Target, 0));

    /// <summary>
    /// Gets the fraction of the target reached, from 0 to 1.
    /// </summary>
    public double Fraction => Target > 0 ? (double)Shown / Target : 0;

    /// <summary>
    /// Formats the progress as "current/target", for example "37/50" or "1,000/1,000".
    /// </summary>
    /// <param name="provider">The culture for the digit grouping.</param>
    /// <returns>The progress text, or an empty string when there is no progress to show.</returns>
    public string ToDisplayText(IFormatProvider? provider) =>
        HasProgress ? string.Format(provider, "{0:N0}/{1:N0}", Shown, Target) : string.Empty;
}
