// <copyright file="WordPathFinder.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Models;

/// <summary>
/// Finds the tiles a word is traced through on a board, by the same rules the word validator checks: adjacent tiles,
/// each used once, blocked tiles never, and a two-letter tile (QU, TH...) matching both of its letters.
/// </summary>
/// <remarks>
/// The search is deterministic: it starts from the tiles in row-major order and tries each tile's neighbors in the
/// board's own order, so a word always gives the same path on the same board.
/// </remarks>
public static class WordPathFinder
{
    /// <summary>
    /// Finds a path for a word.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="word">The word, in any case.</param>
    /// <param name="path">The tiles in tracing order, or an empty list when the word cannot be traced.</param>
    /// <returns><see langword="true"/> if the word can be traced on the board.</returns>
    public static bool TryFind(GameBoard board, string word, out IReadOnlyList<BoardCell> path)
    {
        ArgumentNullException.ThrowIfNull(board);
        path = [];
        if (string.IsNullOrWhiteSpace(word))
        {
            return false;
        }

        string normalized = word.Trim().ToUpperInvariant();
        byte[][] visited = new byte[board.Rows][];
        for (int row = 0; row < board.Rows; row++)
        {
            visited[row] = new byte[board.Columns];
        }

        List<BoardCell> trail = new(normalized.Length);
        if (!board.AllCells.Any(cell => Extend(board, normalized, 0, cell, visited, trail)))
        {
            return false;
        }

        path = [.. trail];
        return true;
    }

    private static bool Extend(GameBoard board, string word, int charIndex, BoardCell cell, byte[][] visited, List<BoardCell> trail)
    {
        if (cell.IsBlocked || visited[cell.Row][cell.Column] >= (cell.Echoes ? 2 : 1) || !Matches(word, charIndex, cell))
        {
            return false;
        }

        int next = charIndex + cell.Letter.Length;
        trail.Add(cell);
        if (next == word.Length)
        {
            return true;
        }

        visited[cell.Row][cell.Column]++;
        bool traced = board.GetNeighbors(cell).Any(neighbor => Extend(board, word, next, neighbor, visited, trail));
        visited[cell.Row][cell.Column]--;
        if (!traced)
        {
            trail.RemoveAt(trail.Count - 1);
        }

        return traced;
    }

    private static bool Matches(string word, int charIndex, BoardCell cell)
    {
        string letter = cell.Letter;
        return letter.Length > 0
            && charIndex + letter.Length <= word.Length
            && string.CompareOrdinal(word, charIndex, letter, 0, letter.Length) == 0;
    }
}
