// <copyright file="Onboarding.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Repositories;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// First-run onboarding, remembered in the settings database: <see cref="TracingSeenKey"/> and
/// <see cref="ArcadePrimerSeenKey"/>. A settings read that fails counts as seen, so a broken database never traps a
/// player in the tutorial.
/// </summary>
/// <param name="settings">The settings database.</param>
/// <param name="logger">The logger.</param>
public sealed class Onboarding(ISettingsRepository settings, ILogger<Onboarding> logger) : IOnboarding
{
    /// <summary>The setting that remembers the tracing tutorial.</summary>
    public const string TracingSeenKey = "Onboarding.TracingSeen";

    /// <summary>The setting that remembers the Arcade primer.</summary>
    public const string ArcadePrimerSeenKey = "Onboarding.ArcadePrimerSeen";

    private readonly ISettingsRepository _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly ILogger<Onboarding> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc/>
    public GameSetup? PendingRound { get; private set; }

    /// <inheritdoc/>
    public TutorialReturn ReturnTo { get; private set; } = TutorialReturn.PlayRound;

    /// <inheritdoc/>
    public Task<bool> NeedsTracingAsync() => NeedsAsync(TracingSeenKey);

    /// <inheritdoc/>
    public Task MarkTracingSeenAsync() => MarkAsync(TracingSeenKey);

    /// <inheritdoc/>
    public Task<bool> NeedsArcadePrimerAsync() => NeedsAsync(ArcadePrimerSeenKey);

    /// <inheritdoc/>
    public Task MarkArcadePrimerSeenAsync() => MarkAsync(ArcadePrimerSeenKey);

    /// <inheritdoc/>
    public void Request(GameSetup? round, TutorialReturn returnTo)
    {
        PendingRound = round;
        ReturnTo = returnTo;
    }

    private async Task<bool> NeedsAsync(string key)
    {
        try
        {
            string? seen = await _settings.GetAsync(key).ConfigureAwait(true);
            return !(bool.TryParse(seen, out bool value) && value);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't read {Key}; skipping it", key);
            return false;
        }
    }

    private async Task MarkAsync(string key)
    {
        try
        {
            await _settings.SetAsync(key, bool.TrueString).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't save {Key}", key);
        }
    }
}
