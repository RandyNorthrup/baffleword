// <copyright file="EffectsSettings.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Repositories;
using Baffleword.Fx;
using Microsoft.Extensions.Logging;

/// <summary>
/// Persists the effects preferences under <see cref="ReducedMotionKey"/> and <see cref="QualityKey"/> and applies
/// them to the shared <see cref="IFxService"/>, which forwards them to every effects layer and the tile juice.
/// </summary>
public sealed class EffectsSettings : IEffectsSettings
{
    /// <summary>
    /// The settings key that stores reduced motion ("True" or "False").
    /// </summary>
    public const string ReducedMotionKey = "ReducedMotion";

    /// <summary>
    /// The settings key that stores the effects quality ("Auto", "High" or "Low").
    /// </summary>
    public const string QualityKey = "EffectsQuality";

    private readonly ISettingsRepository _settingsRepository;
    private readonly IFxService _effects;
    private readonly ILogger<EffectsSettings> _logger;
    private readonly IPlatformMotion? _platform;

    /// <summary>
    /// Initializes a new instance of the <see cref="EffectsSettings"/> class.
    /// </summary>
    /// <param name="settingsRepository">The settings repository.</param>
    /// <param name="effects">The effects service that receives the preferences.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="platform">The operating system's motion setting, followed until the player chooses; none when omitted.</param>
    public EffectsSettings(ISettingsRepository settingsRepository, IFxService effects, ILogger<EffectsSettings> logger, IPlatformMotion? platform = null)
    {
        _platform = platform;
        _settingsRepository = settingsRepository ?? throw new ArgumentNullException(nameof(settingsRepository));
        _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public bool ReducedMotion { get; private set; }

    /// <inheritdoc/>
    public FxQualityMode Quality { get; private set; } = FxQualityMode.Auto;

    /// <inheritdoc/>
    public async Task LoadAsync()
    {
        bool reducedMotion = false;
        FxQualityMode quality = FxQualityMode.Auto;
        try
        {
            string? storedMotion = await _settingsRepository.GetAsync(ReducedMotionKey).ConfigureAwait(true);
            if (storedMotion is null)
            {
                // No choice of the player's yet: follow the operating system's own setting (it isn't stored, so a
                // change there is followed too, until the player chooses in Settings).
                reducedMotion = _platform?.PrefersReducedMotion() ?? false;
            }
            else if (!bool.TryParse(storedMotion.Trim(), out reducedMotion))
            {
                _logger.LogWarning("Ignoring unknown reduced-motion setting {Value}; using off", storedMotion);
                reducedMotion = false;
            }

            string? storedQuality = await _settingsRepository.GetAsync(QualityKey).ConfigureAwait(true);
            if (storedQuality is not null && !TryParseQuality(storedQuality, out quality))
            {
                _logger.LogWarning("Ignoring unknown effects-quality setting {Value}; using Auto", storedQuality);
                quality = FxQualityMode.Auto;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error loading effects settings; using the defaults");
            reducedMotion = false;
            quality = FxQualityMode.Auto;
        }

        ApplyQuality(quality);
        ApplyReducedMotion(reducedMotion);
    }

    /// <inheritdoc/>
    public async Task SetReducedMotionAsync(bool enabled)
    {
        ApplyReducedMotion(enabled);
        await _settingsRepository.SetAsync(ReducedMotionKey, enabled.ToString()).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public async Task SetQualityAsync(FxQualityMode quality)
    {
        if (!Enum.IsDefined(quality))
        {
            throw new ArgumentOutOfRangeException(nameof(quality), quality, "Unknown effects quality.");
        }

        ApplyQuality(quality);
        await _settingsRepository.SetAsync(QualityKey, quality.ToString()).ConfigureAwait(true);
    }

    /// <summary>
    /// Parses a stored quality value (case-insensitive name; numeric values are rejected).
    /// </summary>
    /// <param name="value">The stored value.</param>
    /// <param name="quality">The parsed quality, or <see cref="FxQualityMode.Auto"/> on failure.</param>
    /// <returns><see langword="true"/> when the value names a defined quality.</returns>
    internal static bool TryParseQuality(string? value, out FxQualityMode quality)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && !char.IsAsciiDigit(value.Trim()[0])
            && Enum.TryParse(value.Trim(), ignoreCase: true, out quality)
            && Enum.IsDefined(quality))
        {
            return true;
        }

        quality = FxQualityMode.Auto;
        return false;
    }

    private void ApplyReducedMotion(bool enabled)
    {
        ReducedMotion = enabled;
        _effects.SetReducedMotion(enabled);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Reduced motion {State}", enabled ? "on" : "off");
        }
    }

    private void ApplyQuality(FxQualityMode quality)
    {
        Quality = quality;
        _effects.SetQuality(quality);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Effects quality set to {Quality}", quality);
        }
    }
}
