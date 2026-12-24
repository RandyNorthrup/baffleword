// <copyright file="IStatisticsService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// Tracks and retrieves lifetime player statistics, kept per setup (play style, board and variants).
/// </summary>
public interface IStatisticsService
{
    /// <summary>
    /// Updates the statistics of the round's own setup after a completed round. A Casual or Custom round never changes
    /// Tournament statistics.
    /// </summary>
    /// <param name="round">The completed game round.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task UpdateStatisticsAsync(GameRound round);

    /// <summary>
    /// Gets the lifetime statistics of every play style together. The highest round score and the ranked round count
    /// come from ranked rounds only.
    /// </summary>
    /// <returns>The player's lifetime statistics.</returns>
    Task<GameStatistics> GetStatisticsAsync();

    /// <summary>
    /// Gets the lifetime statistics of one play style and/or one board. Without a style, the highest round score and the
    /// ranked round count come from ranked rounds only, as in <see cref="GetStatisticsAsync()"/>. Tournament statistics
    /// recorded before boards were tracked count for Tournament but for no single board.
    /// </summary>
    /// <param name="style">The play style, or <see langword="null"/> for every style.</param>
    /// <param name="board">The board, or <see langword="null"/> for every board.</param>
    /// <returns>The matching lifetime statistics.</returns>
    Task<GameStatistics> GetStatisticsAsync(PlayStyle? style, GameMode? board);

    /// <summary>
    /// Gets the lifetime statistics of one play style, board and display variant, any of which may be left open, as in
    /// <see cref="GetStatisticsAsync(PlayStyle?, GameMode?)"/>. The display variant picks rounds by how their letters
    /// were shown: <see cref="GameVariants.Numbers"/>, <see cref="GameVariants.Cipher"/>, or
    /// <see cref="GameVariants.None"/> for plain letters (board codes and Practice count by their display variant).
    /// </summary>
    /// <param name="style">The play style, or <see langword="null"/> for every style.</param>
    /// <param name="board">The board, or <see langword="null"/> for every board.</param>
    /// <param name="displayVariant">The display variant, or <see langword="null"/> for every variant.</param>
    /// <returns>The matching lifetime statistics.</returns>
    Task<GameStatistics> GetStatisticsAsync(PlayStyle? style, GameMode? board, GameVariants? displayVariant);
}
