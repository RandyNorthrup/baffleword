// <copyright file="GameSession.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// Holds the current <see cref="GameSetup"/> in memory and remembers the last one chosen under the
/// <see cref="LastSetupSettingKey"/> setting, and the last one of each play style under
/// <see cref="LastSetupSettingKeyFor"/> (<see cref="GameSetupJson"/> format).
/// </summary>
public sealed class GameSession : IGameSession
{
    /// <summary>
    /// The settings key that stores the last setup the player chose.
    /// </summary>
    public const string LastSetupSettingKey = "LastSetup";

    private readonly ISettingsRepository _settingsRepository;
    private readonly ILogger<GameSession> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameSession"/> class.
    /// </summary>
    /// <param name="settingsRepository">The settings repository that keeps the last setup.</param>
    /// <param name="logger">The logger instance.</param>
    public GameSession(ISettingsRepository settingsRepository, ILogger<GameSession> logger)
    {
        _settingsRepository = settingsRepository ?? throw new ArgumentNullException(nameof(settingsRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public GameSetup CurrentSetup { get; private set; } = GameSetup.Tournament(GameMode.Standard);

    /// <summary>
    /// Gets the settings key that stores the last setup of a play style, for example <c>LastSetup.Custom</c>.
    /// </summary>
    /// <param name="style">The play style.</param>
    /// <returns>The settings key.</returns>
    public static string LastSetupSettingKeyFor(PlayStyle style) => LastSetupSettingKey + "." + GameSetup.FormatPlayStyleKey(style);

    /// <inheritdoc/>
    public async Task SelectAsync(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        CurrentSetup = setup;

        try
        {
            string json = GameSetupJson.ToJson(setup);
            await _settingsRepository.SetAsync(LastSetupSettingKey, json).ConfigureAwait(true);
            await _settingsRepository.SetAsync(LastSetupSettingKeyFor(setup.Style), json).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Could not save the last game setup; the round still starts");
        }
    }

    /// <inheritdoc/>
    public Task<GameSetup?> LoadLastSetupAsync() => LoadAsync(LastSetupSettingKey, style: null);

    /// <inheritdoc/>
    public async Task<GameSetup?> LoadLastSetupAsync(PlayStyle style)
    {
        GameSetup? setup = await LoadAsync(LastSetupSettingKeyFor(style), style).ConfigureAwait(true);
        if (setup is not null)
        {
            return setup;
        }

        // A setup saved before per-style memory existed still counts when it is of this style.
        GameSetup? last = await LoadLastSetupAsync().ConfigureAwait(true);
        return last?.Style == style ? last : null;
    }

    private async Task<GameSetup?> LoadAsync(string key, PlayStyle? style)
    {
        string? stored;
        try
        {
            stored = await _settingsRepository.GetAsync(key).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Could not read the saved game setup {Key}", key);
            return null;
        }

        if (stored is null)
        {
            return null;
        }

        if (GameSetupJson.TryParse(stored, out GameSetup? setup) && (style is null || setup.Style == style))
        {
            return setup;
        }

        _logger.LogWarning("Ignoring an unreadable saved game setup {Key}: {Value}", key, stored);
        return null;
    }
}
