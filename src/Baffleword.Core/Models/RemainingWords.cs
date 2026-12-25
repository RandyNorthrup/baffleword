// <copyright file="RemainingWords.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Models;

/// <summary>
/// Counts the words still to find on a solved board, grouped by length.
/// </summary>
public static class RemainingWords
{
    /// <summary>
    /// Groups a board's words by length and counts how many of each length have been found. Found words are matched
    /// case-insensitively and each counts once; a found word that is not one of the board's words (which a correct
    /// solver never produces) is ignored rather than making a count go wrong.
    /// </summary>
    /// <param name="boardWords">Every word on the board, for example <see cref="GameRound.AllPossibleWords"/>.</param>
    /// <param name="foundWords">The words the player has found.</param>
    /// <returns>One group per word length on the board, shortest first.</returns>
    public static IReadOnlyList<WordLengthGroup> ByLength(IEnumerable<string> boardWords, IEnumerable<string> foundWords)
    {
        ArgumentNullException.ThrowIfNull(boardWords);
        ArgumentNullException.ThrowIfNull(foundWords);

        HashSet<string> board = new(boardWords, StringComparer.OrdinalIgnoreCase);
        HashSet<string> found = new(foundWords.Where(board.Contains), StringComparer.OrdinalIgnoreCase);

        return [
            .. board
                .GroupBy(word => word.Length)
                .OrderBy(group => group.Key)
                .Select(group => new WordLengthGroup(group.Key, group.Count(), group.Count(found.Contains)))
        ];
    }
}
