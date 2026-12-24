// <copyright file="IEffectsSettings.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Fx;

/// <summary>
/// Loads, applies and persists the player's visual-effects preferences: reduced motion and effects quality.
/// </summary>
public interface IEffectsSettings
{
    /// <summary>
    /// Gets a value indicating whether reduced motion is on: no shake, flashes, hops or sliding toasts.
    /// </summary>
    bool ReducedMotion { get; }

    /// <summary>
    /// Gets the effects-quality preference currently applied.
    /// </summary>
    FxQualityMode Quality { get; }

    /// <summary>
    /// Reads the stored preferences and applies them to the effects service. Missing or unreadable settings apply
    /// the defaults (reduced motion off, Auto quality); this method never throws for storage failures.
    /// </summary>
    /// <returns>A task that completes once the preferences have been applied.</returns>
    Task LoadAsync();

    /// <summary>
    /// Turns reduced motion on or off immediately, then persists the choice.
    /// </summary>
    /// <param name="enabled">Whether reduced motion is on.</param>
    /// <returns>A task that completes once the choice has been saved.</returns>
    Task SetReducedMotionAsync(bool enabled);

    /// <summary>
    /// Applies an effects-quality preference immediately, then persists it.
    /// </summary>
    /// <param name="quality">The preference.</param>
    /// <returns>A task that completes once the preference has been saved.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="FxQualityMode"/>.</exception>
    Task SetQualityAsync(FxQualityMode quality);
}
