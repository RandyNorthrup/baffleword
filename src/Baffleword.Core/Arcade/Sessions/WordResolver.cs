// <copyright file="WordResolver.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Text;
using Baffleword.Core.Dictionary;

/// <summary>
/// Reads a traced path on an arcade board as a word. Unlike a Tournament round, which checks a word anywhere on its
/// board, the arcade judges the exact tiles traced, because those tiles burst and their modifiers count.
/// </summary>
/// <remarks>
/// <para>
/// A path must stay on the board, use each square once, move to a neighboring square each step and use only tiles that
/// can be traced; otherwise it is <see cref="ArcadeWordStatus.Rejected"/>. A wildcard is one letter, so it counts once
/// toward the minimum length.
/// </para>
/// <para>
/// A path with wildcards tries every letter on each (pruned by the dictionary's prefixes) and keeps the valid words.
/// The best one not found yet wins: the most points before multipliers, then the first in alphabetical order. When
/// every word it can spell was found already, it is <see cref="ArcadeWordStatus.AlreadyFound"/>.
/// </para>
/// </remarks>
public sealed class WordResolver
{
    /// <summary>The character a wildcard shows as in a word that isn't one.</summary>
    public const char WildcardMark = '?';

    private readonly IDictionaryProvider _dictionary;

    /// <summary>
    /// Initializes a new instance of the <see cref="WordResolver"/> class.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="minimumWordLength">The fewest letters a word needs.</param>
    public WordResolver(IDictionaryProvider dictionary, int minimumWordLength)
    {
        _dictionary = dictionary ?? throw new ArgumentNullException(nameof(dictionary));
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumWordLength, 1);
        MinimumWordLength = minimumWordLength;
    }

    /// <summary>Gets the fewest letters a word needs.</summary>
    public int MinimumWordLength { get; }

    /// <summary>
    /// Gets a value indicating whether a path can be traced on a board: on the board, each square once, each step to a
    /// neighbor, every tile traceable.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="path">The path.</param>
    /// <returns><see langword="true"/> when the path can be traced.</returns>
    public static bool IsTraceable(ArcadeBoard board, IReadOnlyList<TilePosition> path)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(path);
        if (path.Count == 0)
        {
            return false;
        }

        var seen = new Dictionary<TilePosition, int>();
        for (int i = 0; i < path.Count; i++)
        {
            TilePosition square = path[i];
            if (!board.Contains(square) || seen.GetValueOrDefault(square) >= (board.TileAt(square).Has("echo") ? 2 : 1) || !board.CanTrace(square)
                || (i > 0 && !board.CanConnect(path[i - 1], square)))
            {
                return false;
            }

            seen[square] = seen.GetValueOrDefault(square) + 1;
        }

        return true;
    }

    /// <summary>
    /// Reads a path.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="path">The traced squares, in order.</param>
    /// <param name="found">The words the session found already, upper case.</param>
    /// <param name="rank">The points a candidate word scores before multipliers, to choose between wildcard letters.</param>
    /// <returns>What the path spells.</returns>
    public WordResolution Resolve(ArcadeBoard board, IReadOnlyList<TilePosition> path, IReadOnlySet<string> found, Func<string, int> rank)
    {
        ArgumentNullException.ThrowIfNull(found);
        ArgumentNullException.ThrowIfNull(rank);
        if (!IsTraceable(board, path))
        {
            return new WordResolution(ArcadeWordStatus.Rejected, string.Empty, []);
        }

        string?[] segments = [.. path.Select(square => board.TileAt(square).IsWildcard ? null : board.TileAt(square).Face)];
        string traced = string.Concat(segments.Select(face => face ?? WildcardMark.ToString()));
        if (traced.Length < MinimumWordLength)
        {
            return new WordResolution(ArcadeWordStatus.TooShort, traced, []);
        }

        var candidates = new List<(string Word, char[] Letters)>();
        Fill(segments, 0, new StringBuilder(traced.Length), new List<char>(), candidates);
        if (candidates.Count == 0)
        {
            return new WordResolution(ArcadeWordStatus.NotAWord, traced, []);
        }

        List<(string Word, char[] Letters, int Points)> ranked = [
            .. candidates
                .Select(candidate => (candidate.Word, candidate.Letters, Points: rank(candidate.Word)))
                .OrderByDescending(candidate => candidate.Points)
                .ThenBy(candidate => candidate.Word, StringComparer.Ordinal)
        ];
        foreach ((string word, char[] letters, _) in ranked)
        {
            if (!found.Contains(word))
            {
                return new WordResolution(ArcadeWordStatus.Valid, word, letters);
            }
        }

        return new WordResolution(ArcadeWordStatus.AlreadyFound, ranked[0].Word, ranked[0].Letters);
    }

    private void Fill(string?[] segments, int index, StringBuilder prefix, List<char> letters, List<(string Word, char[] Letters)> candidates)
    {
        if (index == segments.Length)
        {
            string word = prefix.ToString();
            if (_dictionary.IsValidWord(word))
            {
                candidates.Add((word, [.. letters]));
            }

            return;
        }

        if (segments[index] is { } face)
        {
            prefix.Append(face);
            if (_dictionary.HasPrefix(prefix.ToString()))
            {
                Fill(segments, index + 1, prefix, letters, candidates);
            }

            prefix.Length -= face.Length;
            return;
        }

        for (char letter = 'A'; letter <= 'Z'; letter++)
        {
            prefix.Append(letter);
            if (_dictionary.HasPrefix(prefix.ToString()))
            {
                letters.Add(letter);
                Fill(segments, index + 1, prefix, letters, candidates);
                letters.RemoveAt(letters.Count - 1);
            }

            prefix.Length--;
        }
    }
}
