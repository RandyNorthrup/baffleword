// <copyright file="AppExit.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Microsoft.Extensions.Logging;

/// <summary>
/// Quits the game: the window's state is saved first, so the next start opens where the player left, then the
/// application lifetime shuts down. A failed save is logged and the game still exits.
/// </summary>
public sealed class AppExit : IAppExit
{
    private readonly Func<Task> _saveWindowState;
    private readonly Action _shutdown;
    private readonly ILogger<AppExit> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AppExit"/> class.
    /// </summary>
    /// <param name="saveWindowState">Saves the main window's display state.</param>
    /// <param name="shutdown">Shuts the application lifetime down.</param>
    /// <param name="logger">The logger instance.</param>
    public AppExit(Func<Task> saveWindowState, Action shutdown, ILogger<AppExit> logger)
    {
        _saveWindowState = saveWindowState ?? throw new ArgumentNullException(nameof(saveWindowState));
        _shutdown = shutdown ?? throw new ArgumentNullException(nameof(shutdown));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task ExitAsync()
    {
        try
        {
            await _saveWindowState().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error saving the window state on quit");
        }

        _logger.LogInformation("Quitting from the title");
        _shutdown();
    }
}
