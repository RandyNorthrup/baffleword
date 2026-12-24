// <copyright file="ThemeService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Avalonia.Styling;
using Baffleword.Core.Repositories;
using Microsoft.Extensions.Logging;

/// <summary>
/// Persists the theme preference under the <see cref="SettingKey"/> setting and applies it to the
/// <see cref="IThemeVariantTarget"/>.
/// </summary>
public sealed class ThemeService : IThemeService
{
    /// <summary>
    /// The settings key that stores the preference ("System", "Light" or "Dark").
    /// </summary>
    public const string SettingKey = "Theme";

    private readonly ISettingsRepository _settingsRepository;
    private readonly IThemeVariantTarget _target;
    private readonly ILogger<ThemeService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ThemeService"/> class.
    /// </summary>
    /// <param name="settingsRepository">The settings repository.</param>
    /// <param name="target">Receives the theme variant (the application).</param>
    /// <param name="logger">The logger instance.</param>
    public ThemeService(ISettingsRepository settingsRepository, IThemeVariantTarget target, ILogger<ThemeService> logger)
    {
        _settingsRepository = settingsRepository ?? throw new ArgumentNullException(nameof(settingsRepository));
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public ThemePreference CurrentPreference { get; private set; } = ThemePreference.System;

    /// <inheritdoc/>
    public async Task LoadAsync()
    {
        ThemePreference preference = ThemePreference.System;
        try
        {
            string? stored = await _settingsRepository.GetAsync(SettingKey).ConfigureAwait(true);
            if (stored is not null && !TryParsePreference(stored, out preference))
            {
                _logger.LogWarning("Ignoring unknown theme setting {Value}; using System", stored);
                preference = ThemePreference.System;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error loading theme setting; using System");
            preference = ThemePreference.System;
        }

        Apply(preference);
    }

    /// <inheritdoc/>
    public async Task SetPreferenceAsync(ThemePreference preference)
    {
        if (!Enum.IsDefined(preference))
        {
            throw new ArgumentOutOfRangeException(nameof(preference), preference, "Unknown theme preference.");
        }

        Apply(preference);
        await _settingsRepository.SetAsync(SettingKey, preference.ToString()).ConfigureAwait(true);
    }

    /// <summary>
    /// Maps a preference to the Avalonia theme variant that implements it.
    /// </summary>
    /// <param name="preference">The preference.</param>
    /// <returns><see cref="ThemeVariant.Light"/>, <see cref="ThemeVariant.Dark"/>, or <see cref="ThemeVariant.Default"/> for System.</returns>
    internal static ThemeVariant ToThemeVariant(ThemePreference preference) => preference switch
    {
        ThemePreference.Light => ThemeVariant.Light,
        ThemePreference.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };

    /// <summary>
    /// Parses a stored setting value (case-insensitive name; numeric values are rejected).
    /// </summary>
    /// <param name="value">The stored value.</param>
    /// <param name="preference">The parsed preference, or <see cref="ThemePreference.System"/> on failure.</param>
    /// <returns><see langword="true"/> when the value names a defined preference.</returns>
    internal static bool TryParsePreference(string? value, out ThemePreference preference)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && !char.IsAsciiDigit(value.Trim()[0])
            && Enum.TryParse(value.Trim(), ignoreCase: true, out preference)
            && Enum.IsDefined(preference))
        {
            return true;
        }

        preference = ThemePreference.System;
        return false;
    }

    private void Apply(ThemePreference preference)
    {
        CurrentPreference = preference;
        _target.RequestedThemeVariant = ToThemeVariant(preference);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Theme set to {Preference}", preference);
        }
    }
}
