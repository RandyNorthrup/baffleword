// <copyright file="CipherBoard.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Variants;

using Baffleword.Core.Hints;
using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>
/// One Cipher round's puzzle: the round's <see cref="CipherKey"/>, the letters on its board, and which of them the
/// player has revealed. Every tile shows its letters as symbols until they are revealed.
/// </summary>
/// <remarks>
/// <para>
/// <b>Start.</b> A round begins with one letter revealed per row of the board (4 on 4 x 4, 5 on 5 x 5, 6 on 6 x 6),
/// at least <see cref="StartVowels"/> of them vowels when the board has that many, and never every letter on the board.
/// The key and the start reveals are drawn from the board seed on <see cref="Stream"/>, a PCG stream of their own, so
/// they never disturb the board's dice and the same board code always brings back the same puzzle.
/// </para>
/// <para>
/// <b>Reveals.</b> Finding a valid word reveals every letter in it, everywhere on the board (<see cref="Reveal"/>).
/// Nothing else reveals a letter: not an invalid trace, not a word found again, not a hint. The puzzle is solved when
/// every letter on the board is revealed (<see cref="IsComplete"/>); letters that are not on the board are never part
/// of it.
/// </para>
/// </remarks>
public sealed class CipherBoard
{
    /// <summary>
    /// The PCG stream (<see cref="SeededRandomSource.FromSeedAndStream"/>) the key and start reveals are drawn on:
    /// "CIPHERKY" in ASCII. Boards are dealt on the default stream, so the two never share a sequence.
    /// </summary>
    public const ulong Stream = 0x4349_5048_4552_4B59UL;

    /// <summary>The fewest vowels among the letters revealed at the start, when the board has that many.</summary>
    public const int StartVowels = 2;

    /// <summary>The letters that count as vowels for the start reveals.</summary>
    public const string Vowels = "AEIOU";

    private readonly char[] _boardLetters;
    private readonly char[] _startReveals;
    private readonly HashSet<char> _revealed;

    private CipherBoard(CipherKey key, char[] boardLetters, char[] startReveals)
    {
        Key = key;
        _boardLetters = boardLetters;
        _startReveals = startReveals;
        _revealed = [.. startReveals];
    }

    /// <summary>
    /// Gets the round's key.
    /// </summary>
    public CipherKey Key { get; }

    /// <summary>
    /// Gets the distinct letters on the board, A to Z (both letters of a two-letter tile count).
    /// </summary>
    public IReadOnlyList<char> BoardLetters => _boardLetters;

    /// <summary>
    /// Gets the letters revealed when the round started, A to Z.
    /// </summary>
    public IReadOnlyList<char> StartReveals => _startReveals;

    /// <summary>
    /// Gets the number of letters revealed so far.
    /// </summary>
    public int RevealedCount => _revealed.Count;

    /// <summary>
    /// Gets the number of distinct letters on the board.
    /// </summary>
    public int BoardLetterCount => _boardLetters.Length;

    /// <summary>
    /// Gets a value indicating whether every letter on the board is revealed: the whole key is known.
    /// </summary>
    public bool IsComplete => _revealed.Count == _boardLetters.Length;

    /// <summary>
    /// Starts a board's puzzle: draws its key and its start reveals from the seed.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="seed">The round's board seed (see <see cref="SeedFor"/>).</param>
    /// <returns>The puzzle with only the start reveals revealed.</returns>
    public static CipherBoard Start(GameBoard board, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(board);
        SeededRandomSource random = SeededRandomSource.FromSeedAndStream(seed, Stream);
        CipherKey key = CipherKey.Draw(random);
        char[] letters = [.. LettersOn(board)];
        return new CipherBoard(key, letters, DrawStartReveals(random, letters, StartRevealsFor(board)));
    }

    /// <summary>
    /// Rebuilds a round's puzzle as it ended: the start reveals, then each valid word in the order it was found.
    /// </summary>
    /// <param name="round">The round.</param>
    /// <returns>The puzzle with every reveal of the round applied.</returns>
    public static CipherBoard Replay(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        CipherBoard cipher = Start(round.Board, SeedFor(round));
        foreach (WordResult word in round.SubmittedWords)
        {
            if (word.Status == WordStatus.Valid)
            {
                cipher.Reveal(word.Word);
            }
        }

        return cipher;
    }

    /// <summary>
    /// Gets the seed a round's puzzle is drawn from: the seed of the board the round is played on, the one its board
    /// code carries. A round given a board that no seed describes uses a stable hash of its letters instead.
    /// </summary>
    /// <param name="round">The round.</param>
    /// <returns>The seed.</returns>
    public static ulong SeedFor(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        return round.BoardSeed is { } seed ? seed.Value : HintService.SeedFor(round);
    }

    /// <summary>
    /// Gets how many letters a board starts with revealed: one per row, so 4 on 4 x 4, 5 on 5 x 5 and 6 on 6 x 6.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The number of start reveals, before leaving at least one letter hidden.</returns>
    public static int StartRevealsFor(GameBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);
        return Math.Min(board.Rows, board.Columns);
    }

    /// <summary>
    /// Gets the distinct letters on a board, A to Z: every letter of every tile that is not blocked.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The letters.</returns>
    public static IReadOnlyList<char> LettersOn(GameBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);
        return [
            .. board.AllCells
                .Where(cell => !cell.IsBlocked)
                .SelectMany(cell => cell.Letter)
                .Select(char.ToUpperInvariant)
                .Where(char.IsAsciiLetterUpper)
                .Distinct()
                .Order()
        ];
    }

    /// <summary>
    /// Lists the letters revealed so far, A to Z.
    /// </summary>
    /// <returns>The letters.</returns>
    public IReadOnlyList<char> RevealedLetters() => [.. _boardLetters.Where(_revealed.Contains)];

    /// <summary>
    /// Gets a value indicating whether a letter is on the board.
    /// </summary>
    /// <param name="letter">The letter, in either case.</param>
    /// <returns><see langword="true"/> if some tile shows it.</returns>
    public bool IsOnBoard(char letter) => Array.IndexOf(_boardLetters, char.ToUpperInvariant(letter)) >= 0;

    /// <summary>
    /// Gets a value indicating whether a letter is revealed.
    /// </summary>
    /// <param name="letter">The letter, in either case.</param>
    /// <returns><see langword="true"/> if the tiles show it as a letter.</returns>
    public bool IsRevealed(char letter) => _revealed.Contains(char.ToUpperInvariant(letter));

    /// <summary>
    /// Reveals every letter of a word the player found, everywhere on the board. Call it only for a valid word: the
    /// puzzle reveals whatever it is given.
    /// </summary>
    /// <param name="word">The word found.</param>
    /// <returns>The letters this word revealed for the first time, in the order they appear in it.</returns>
    public IReadOnlyList<char> Reveal(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        List<char> revealed = [];
        foreach (char character in word)
        {
            char letter = char.ToUpperInvariant(character);
            if (IsOnBoard(letter) && _revealed.Add(letter))
            {
                revealed.Add(letter);
            }
        }

        return revealed;
    }

    private static char[] DrawStartReveals(IRandomSource random, char[] letters, int perBoard)
    {
        // Never reveal the whole board at the start: something is always left to decode.
        int target = Math.Min(perBoard, Math.Max(0, letters.Length - 1));
        char[] vowels = [.. letters.Where(letter => Vowels.Contains(letter, StringComparison.Ordinal))];
        random.Shuffle(vowels.AsSpan());
        int vowelCount = Math.Min(StartVowels, Math.Min(vowels.Length, target));
        List<char> chosen = [.. vowels.Take(vowelCount)];

        char[] rest = [.. letters.Where(letter => !chosen.Contains(letter))];
        random.Shuffle(rest.AsSpan());
        chosen.AddRange(rest.Take(target - vowelCount));
        chosen.Sort();
        return [.. chosen];
    }
}
