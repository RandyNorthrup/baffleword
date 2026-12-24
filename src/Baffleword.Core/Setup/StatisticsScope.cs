// <copyright file="StatisticsScope.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Setup;

using Baffleword.Core.Models;

/// <summary>
/// Identifies the lifetime statistics of one kind of round: its play style, board and variants. Every completed round
/// adds to the statistics of its own scope only, so a Casual or Custom round never changes Tournament figures.
/// </summary>
/// <remarks>
/// The fields are the stable texts the data layer stores: <see cref="GameSetup.PlayStyleKey"/>, the
/// <see cref="GameMode"/> member name and <see cref="GameSetup.VariantsKey"/>. Statistics saved before they were kept
/// by setup were all Tournament play, but their board was not recorded; they live in <see cref="Legacy"/>, whose board
/// key is <see cref="UnknownBoard"/>.
/// </remarks>
/// <param name="PlayStyleKey">The play style key, such as <c>Tournament</c>.</param>
/// <param name="BoardKey">The board's member name, such as <c>BigBoard</c>, or <see cref="UnknownBoard"/>.</param>
/// <param name="VariantsKey">The canonical variants key; empty for no variants.</param>
public readonly record struct StatisticsScope(string PlayStyleKey, string BoardKey, string VariantsKey)
{
    /// <summary>
    /// The board key of statistics recorded before they were kept by setup: not known.
    /// </summary>
    public const string UnknownBoard = "";

    /// <summary>
    /// Gets the scope of statistics recorded before they were kept by setup: Tournament play on boards that were not
    /// recorded, with no variants.
    /// </summary>
    public static StatisticsScope Legacy { get; } = new(GameSetup.FormatPlayStyleKey(PlayStyle.Tournament), UnknownBoard, string.Empty);

    /// <summary>
    /// Gets a value indicating whether the scope's board is recorded.
    /// </summary>
    public bool HasBoard => !string.IsNullOrEmpty(BoardKey);

    /// <summary>
    /// Gets the scope that rounds played with <paramref name="setup"/> add to.
    /// </summary>
    /// <param name="setup">The setup.</param>
    /// <returns>The setup's statistics scope.</returns>
    public static StatisticsScope For(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return new StatisticsScope(setup.PlayStyleKey, setup.Board.ToString(), setup.VariantsKey);
    }

    /// <summary>
    /// Reads the scope's play style.
    /// </summary>
    /// <param name="style">The play style, or <see cref="PlayStyle.Tournament"/> when the key is unknown.</param>
    /// <returns><see langword="true"/> if the key names a play style this build knows.</returns>
    public bool TryGetStyle(out PlayStyle style) => GameSetup.TryParsePlayStyleKey(PlayStyleKey, out style);

    /// <summary>
    /// Reads the scope's variants.
    /// </summary>
    /// <param name="variants">The variants, or <see cref="GameVariants.None"/> when the key is unknown.</param>
    /// <returns><see langword="true"/> if the key is a canonical variants key this build knows.</returns>
    public bool TryGetVariants(out GameVariants variants) => GameSetup.TryParseVariantsKey(VariantsKey, out variants);

    /// <summary>
    /// Reads the scope's board.
    /// </summary>
    /// <param name="board">The board, or <see cref="GameMode.Standard"/> when it is not recorded or unknown.</param>
    /// <returns><see langword="true"/> if the board is recorded and names a board this build knows.</returns>
    public bool TryGetBoard(out GameMode board)
    {
        if (HasBoard
            && Enum.TryParse(BoardKey, ignoreCase: false, out GameMode parsed)
            && Enum.IsDefined(parsed)
            && string.Equals(parsed.ToString(), BoardKey, StringComparison.Ordinal))
        {
            board = parsed;
            return true;
        }

        board = GameMode.Standard;
        return false;
    }
}
