// <copyright file="IGameSession.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Setup;

/// <summary>
/// Holds the setup of the round being played, or of the next round to start. Screens that start a round (the Play
/// hub, "New Round" on the results) select a setup here; the game screen starts its round from
/// <see cref="CurrentSetup"/>.
/// </summary>
public interface IGameSession
{
    /// <summary>
    /// Gets the setup the next round starts with. Until a setup is selected this is the Standard Tournament setup.
    /// </summary>
    GameSetup CurrentSetup { get; }

    /// <summary>
    /// Makes <paramref name="setup"/> the current setup at once, then saves it as the last setup the player chose,
    /// both overall and for its play style. Saving is a convenience: a storage failure is logged, never thrown.
    /// </summary>
    /// <param name="setup">The setup for the next round.</param>
    /// <returns>A task that completes once the last setup has been saved, or saving has failed.</returns>
    Task SelectAsync(GameSetup setup);

    /// <summary>
    /// Reads the last setup the player chose, saved by <see cref="SelectAsync"/> in this or an earlier session.
    /// </summary>
    /// <returns>
    /// The last setup, or <see langword="null"/> when none was saved or the saved one cannot be read (for example,
    /// it was written by a newer Baffleword). Storage failures are logged, never thrown.
    /// </returns>
    Task<GameSetup?> LoadLastSetupAsync();

    /// <summary>
    /// Reads the last setup the player chose in one play style, for example the last Custom rules, which the Custom
    /// setup screen starts from. Playing another style in between does not forget it.
    /// </summary>
    /// <param name="style">The play style.</param>
    /// <returns>
    /// The last setup of that style, or <see langword="null"/> when none was saved or it cannot be read. Storage
    /// failures are logged, never thrown.
    /// </returns>
    Task<GameSetup?> LoadLastSetupAsync(PlayStyle style);
}
