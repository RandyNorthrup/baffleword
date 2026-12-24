// <copyright file="IFeatureAvailability.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// Says which game features have shipped in this build.
/// </summary>
public interface IFeatureAvailability
{
    /// <summary>
    /// Gets a value indicating whether a feature is available to the player.
    /// </summary>
    /// <param name="feature">The feature.</param>
    /// <returns><see langword="true"/> if the feature has shipped; otherwise, <see langword="false"/>.</returns>
    bool IsAvailable(AchievementFeature feature);
}
