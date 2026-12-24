// <copyright file="PlayStyle.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Setup;

/// <summary>
/// How a round is played: its rules around the board. Every round is a board, a play style and a set of variants
/// (<see cref="GameSetup"/>).
/// </summary>
/// <remarks>
/// The names are stored with high scores (<see cref="GameSetup.PlayStyleKey"/>) and statistics, so a member must never
/// be renamed. <see cref="Tournament"/>, <see cref="Casual"/>, <see cref="Custom"/>, <see cref="Daily"/> and
/// <see cref="Practice"/> can be played today; <see cref="Arcade"/> is reserved for the milestone that adds it.
/// </remarks>
public enum PlayStyle
{
    /// <summary>
    /// The classic game: each board's official timer and minimum word length, ranked high scores.
    /// </summary>
    Tournament,

    /// <summary>
    /// Untimed, unranked play on the board's official minimum word length, with hints (<see cref="GameSetup.Casual"/>).
    /// </summary>
    Casual,

    /// <summary>
    /// The player's own board, timer, minimum word length and hints choice (<see cref="CustomRules"/>), unranked.
    /// </summary>
    Custom,

    /// <summary>
    /// The board of the day (<see cref="GameSetup.Daily"/>): the same date-seeded board for everyone, under the board's
    /// official Tournament rules, with one ranked attempt per board per day.
    /// </summary>
    Daily,

    /// <summary>
    /// Reserved: the arcade level run and Endless.
    /// </summary>
    Arcade,

    /// <summary>
    /// An unranked replay of a known board under its official rules (<see cref="GameSetup.Practice"/>), such as a Daily
    /// whose attempt is used. It never touches a high-score table, the Daily records or the streak.
    /// </summary>
    Practice,
}
