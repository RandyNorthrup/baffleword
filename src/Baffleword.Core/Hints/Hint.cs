// <copyright file="Hint.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Hints;

using Baffleword.Core.Models;

/// <summary>
/// One hint: a word on the board the player has not found yet, how far the hint goes and the word's path.
/// </summary>
/// <remarks>
/// The word itself is never shown; only the tiles of <see cref="RevealedPath"/> and, from
/// <see cref="HintTier.Opening"/>, the <see cref="Length"/> are.
/// </remarks>
public sealed record Hint
{
    /// <summary>
    /// The number of tiles <see cref="HintTier.Opening"/> reveals.
    /// </summary>
    public const int OpeningTiles = 2;

    /// <summary>
    /// Initializes a new instance of the <see cref="Hint"/> class.
    /// </summary>
    /// <param name="word">The hinted word, upper case.</param>
    /// <param name="tier">How much the hint gives away.</param>
    /// <param name="path">The word's tiles in tracing order.</param>
    /// <exception cref="ArgumentException">The word is empty or the path has no tiles.</exception>
    public Hint(string word, HintTier tier, IReadOnlyList<BoardCell> path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(word);
        ArgumentNullException.ThrowIfNull(path);
        if (path.Count == 0)
        {
            throw new ArgumentException("A hinted word has at least one tile.", nameof(path));
        }

        if (!Enum.IsDefined(tier) || tier == HintTier.None)
        {
            throw new ArgumentOutOfRangeException(nameof(tier), tier, "A hint has a tier from StartTile to FullPath.");
        }

        Word = word;
        Tier = tier;
        Path = path;
        RevealedPath = tier switch
        {
            HintTier.StartTile => [path[0]],
            HintTier.Opening => [.. path.Take(OpeningTiles)],
            _ => path,
        };
    }

    /// <summary>
    /// Gets the hinted word, upper case. The game never shows it.
    /// </summary>
    public string Word { get; }

    /// <summary>
    /// Gets how much the hint gives away.
    /// </summary>
    public HintTier Tier { get; }

    /// <summary>
    /// Gets the word's tiles in tracing order.
    /// </summary>
    public IReadOnlyList<BoardCell> Path { get; }

    /// <summary>
    /// Gets the number of letters in the word (a QU tile counts as two).
    /// </summary>
    public int Length => Word.Length;

    /// <summary>
    /// Gets the tile the word starts on.
    /// </summary>
    public BoardCell StartTile => Path[0];

    /// <summary>
    /// Gets a value indicating whether the hint shows the word's length (<see cref="HintTier.Opening"/> and up).
    /// </summary>
    public bool ShowsLength => Tier >= HintTier.Opening;

    /// <summary>
    /// Gets the tiles this tier shows: the start tile, then the first two tiles, then the whole path.
    /// </summary>
    public IReadOnlyList<BoardCell> RevealedPath { get; }
}
