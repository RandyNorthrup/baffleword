// <copyright file="HighScoreKey.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Models;

using Baffleword.Core.Models;

/// <summary>
/// Identifies one high-score table: the board, play style and variants a round was played with.
/// </summary>
/// <remarks>
/// The data layer stores <see cref="PlayStyle"/> and <see cref="Variants"/> as opaque text and compares
/// them exactly, so callers must always produce the same text for the same setup (for example, variant
/// names sorted and comma-separated). Scores recorded before schema version 2 belong to
/// <see cref="Tournament(GameMode)"/>.
/// </remarks>
/// <param name="GameMode">The board.</param>
/// <param name="PlayStyle">The play style name, such as <c>Tournament</c>.</param>
/// <param name="Variants">The canonical variants text; empty for no variants.</param>
public readonly record struct HighScoreKey(GameMode GameMode, string PlayStyle, string Variants)
{
    /// <summary>
    /// The play style of every score recorded before play styles existed, and of the classic rules.
    /// </summary>
    public const string TournamentPlayStyle = "Tournament";

    /// <summary>
    /// The variants text for a round with no variants.
    /// </summary>
    public const string NoVariants = "";

    /// <summary>
    /// Gets the key for a classic Tournament round on the given board, with no variants.
    /// </summary>
    /// <param name="gameMode">The board.</param>
    /// <returns>The Tournament key for <paramref name="gameMode"/>.</returns>
    public static HighScoreKey Tournament(GameMode gameMode) => new(gameMode, TournamentPlayStyle, NoVariants);
}
