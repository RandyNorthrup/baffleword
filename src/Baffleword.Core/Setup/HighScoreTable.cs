// <copyright file="HighScoreTable.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Setup;

using Baffleword.Core.Models;

/// <summary>
/// Identifies one high-score table: the board, play style and variants that a round was played with.
/// </summary>
/// <remarks>
/// The keys are the stable texts from <see cref="GameSetup.PlayStyleKey"/> and <see cref="GameSetup.VariantsKey"/>,
/// so a table matches the data layer's high-score key field for field: the Tournament table of a board is
/// <c>(board, "Tournament", "")</c>, which also holds every score recorded before setups existed. Seeded rounds share
/// a table per setup; the seed itself is stored with each score, not in the key. Numbers and Cipher rounds rank in
/// tables of their own (<c>"Numbers"</c>, <c>"Cipher"</c>, and <c>"Cipher,Seeded"</c> or <c>"Numbers,Seeded"</c> for
/// their board codes), never in a plain table.
/// </remarks>
/// <param name="Board">The board.</param>
/// <param name="PlayStyleKey">The play style key, such as <c>Tournament</c>.</param>
/// <param name="VariantsKey">The canonical variants key; empty for no variants.</param>
public readonly record struct HighScoreTable(GameMode Board, string PlayStyleKey, string VariantsKey)
{
    /// <summary>
    /// Gets the table that rounds played with <paramref name="setup"/> are ranked in.
    /// </summary>
    /// <param name="setup">The setup.</param>
    /// <returns>The setup's high-score table.</returns>
    public static HighScoreTable For(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return new HighScoreTable(setup.Board, setup.PlayStyleKey, setup.VariantsKey);
    }

    /// <summary>
    /// Gets the classic Tournament table of a board (<see cref="GameSetup.Tournament(GameMode)"/>).
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The board's Tournament table.</returns>
    public static HighScoreTable Tournament(GameMode board) => For(GameSetup.Tournament(board));

    /// <summary>
    /// Gets the Tournament table of a board shown with a display variant: fresh boards played from the Play hub's
    /// Variants cards. Numbers and Cipher each rank apart from the plain Tournament table and from each other.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="variant">Numbers, Cipher, or None for the plain <see cref="Tournament(GameMode)"/> table.</param>
    /// <returns>The variant's Tournament table on that board.</returns>
    public static HighScoreTable Tournament(GameMode board, GameVariants variant) => For(GameSetup.Tournament(board, variant));

    /// <summary>
    /// Gets the Seeded table of a board: every Tournament round played from a board code
    /// (<see cref="GameSetup.Tournament(GameMode, Random.BoardSeed)"/>), whatever the code. Each score keeps its seed, so
    /// the best score on one code is the best of its rows.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The board's Seeded table.</returns>
    public static HighScoreTable Seeded(GameMode board) => For(GameSetup.Tournament(board, seed: default));

    /// <summary>
    /// Gets the Seeded table of a board shown with a display variant: board-code rounds of that variant, each score
    /// keeping its code.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="variant">Numbers, Cipher, or None for the plain <see cref="Seeded(GameMode)"/> table.</param>
    /// <returns>The variant's Seeded table on that board.</returns>
    public static HighScoreTable Seeded(GameMode board, GameVariants variant) => For(GameSetup.Tournament(board, seed: default, variant));
}
