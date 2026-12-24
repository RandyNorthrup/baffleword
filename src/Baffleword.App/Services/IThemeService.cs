// <copyright file="IThemeService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// Loads, applies and persists the player's theme preference.
/// </summary>
public interface IThemeService
{
    /// <summary>
    /// Gets the theme preference currently applied.
    /// </summary>
    ThemePreference CurrentPreference { get; }

    /// <summary>
    /// Reads the stored preference and applies it. A missing or unreadable setting applies
    /// <see cref="ThemePreference.System"/>; this method never throws for storage failures.
    /// </summary>
    /// <returns>A task that completes once the preference has been applied.</returns>
    Task LoadAsync();

    /// <summary>
    /// Applies <paramref name="preference"/> immediately, then persists it.
    /// </summary>
    /// <param name="preference">The preference to apply.</param>
    /// <returns>A task that completes once the preference has been saved.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="ThemePreference"/>.</exception>
    Task SetPreferenceAsync(ThemePreference preference);
}
