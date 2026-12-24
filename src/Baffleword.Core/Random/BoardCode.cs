// <copyright file="BoardCode.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Random;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// A shareable code for one exact board: its size and its <see cref="BoardSeed"/>, with a check symbol that catches
/// typos, written like <c>4-0K3M-9X2Q-HT7B-1K</c>. A Numbers or Cipher board's code also names its variant, written
/// first: <c>N4-...</c> or <c>C4-...</c>.
/// </summary>
/// <remarks>
/// <para>
/// A code is <see cref="SymbolCount"/> symbols from <see cref="BoardSeed"/>'s Crockford base32 alphabet: the board size
/// (4, 5 or 6), the 13 symbols of the seed code, then one check symbol. It is written as the size, then the seed in
/// groups of four, the check symbol closing the last group: <c>S-XXXX-XXXX-XXXX-XC</c>.
/// </para>
/// <para>
/// A code for a display variant (<see cref="Variant"/>) starts with one more symbol, <c>N</c> for Numbers or <c>C</c>
/// for Cipher, written straight before the size (<see cref="VariantSymbolCount"/> symbols in all). No plain code can
/// start with a letter, so the first symbol tells the two apart while the player types. The check symbol covers the
/// variant too. Playing a Cipher code brings back the round's whole key, which is drawn from the seed.
/// </para>
/// <para>
/// Reading forgives what people get wrong when they copy a code by hand: letters in either case, dashes and spaces
/// anywhere (typographic dashes too), O for 0, and I or L for 1, as Crockford base32 allows. U and any other character
/// are refused, and so is a code whose check symbol does not match.
/// </para>
/// <para>
/// The check symbol makes the code a codeword of a one-symbol check over GF(32), built on the primitive polynomial
/// x^5 + x^2 + 1 with α = x: reading the symbols s0 to sn as a polynomial evaluated at α by Horner's rule gives zero.
/// A wrong symbol changes that value by e·α^k, and swapping two symbols d places apart changes it by
/// (a + b)·α^k·(α^d + 1); both are non-zero for every error and every distance below 31, so every single wrong
/// character and every swap of two characters is caught.
/// </para>
/// </remarks>
public readonly record struct BoardCode
{
    /// <summary>
    /// The number of symbols in a plain code, not counting dashes: the size, 13 seed symbols and the check symbol.
    /// </summary>
    public const int SymbolCount = 1 + BoardSeed.CodeLength + 1;

    /// <summary>
    /// The number of symbols in a Numbers or Cipher code: the variant, then everything a plain code has.
    /// </summary>
    public const int VariantSymbolCount = SymbolCount + 1;

    /// <summary>The symbol a Numbers board's code starts with.</summary>
    public const char NumbersSymbol = 'N';

    /// <summary>The symbol a Cipher board's code starts with.</summary>
    public const char CipherSymbol = 'C';

    private const int GroupLength = 4;
    private const char Separator = '-';
    private const int FieldPolynomial = 0x25;
    private const int FieldOverflow = 0x20;

    /// <summary>
    /// Initializes a new instance of the <see cref="BoardCode"/> struct.
    /// </summary>
    /// <param name="board">The board, which sets the code's size symbol.</param>
    /// <param name="seed">The board's seed.</param>
    /// <param name="variant">
    /// The display variant the board is played with: <see cref="GameVariants.Numbers"/>,
    /// <see cref="GameVariants.Cipher"/>, or <see cref="GameVariants.None"/> (the default) for plain letters.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="board"/> is not a known board, or <paramref name="variant"/> is not one display variant.
    /// </exception>
    public BoardCode(GameMode board, BoardSeed seed, GameVariants variant = GameVariants.None)
    {
        if (!Enum.IsDefined(board))
        {
            throw new ArgumentOutOfRangeException(nameof(board), board, "Unknown board.");
        }

        if (variant is not (GameVariants.None or GameVariants.Numbers or GameVariants.Cipher))
        {
            throw new ArgumentOutOfRangeException(nameof(variant), variant, "A board code names one display variant (Numbers or Cipher), or none.");
        }

        Board = board;
        Seed = seed;
        Variant = variant;
    }

    /// <summary>
    /// Gets the board: its size and dice.
    /// </summary>
    public GameMode Board { get; }

    /// <summary>
    /// Gets the board's seed.
    /// </summary>
    public BoardSeed Seed { get; }

    /// <summary>
    /// Gets the display variant the board is played with: Numbers, Cipher, or <see cref="GameVariants.None"/> for plain
    /// letters.
    /// </summary>
    public GameVariants Variant { get; }

    /// <summary>
    /// Gets the code as it is shown and shared, for example <c>4-0K3M-9X2Q-HT7B-1K</c> or <c>C4-0K3M-9X2Q-HT7B-13</c>.
    /// </summary>
    public string Text => Format(Symbols(Board, Seed, Variant), Variant != GameVariants.None);

    /// <summary>
    /// Checks typed text as a board code, for validation as the player types: whether it is empty, a code still being
    /// typed, a mistake (with a message saying what is wrong) or a complete code.
    /// </summary>
    /// <param name="text">The typed text.</param>
    /// <returns>The check result; <see cref="BoardCodeCheck.Code"/> holds the code when it is valid.</returns>
    public static BoardCodeCheck Check(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new BoardCodeCheck(BoardCodeStatus.Empty, string.Empty, 0, null);
        }

        int[] symbols = new int[VariantSymbolCount];
        int count = 0;
        int expected = SymbolCount;
        GameVariants variant = GameVariants.None;
        foreach (char character in text)
        {
            if (IsSeparator(character))
            {
                continue;
            }

            int symbol = BoardSeed.DecodeSymbol(character);
            if (symbol < 0)
            {
                return Invalid(count, NotASymbol(character));
            }

            if (count == 0 && BoardFor(symbol) is null)
            {
                variant = VariantFor(symbol);
                if (variant == GameVariants.None)
                {
                    return Invalid(count, "A board code starts with its board size (4, 5 or 6), or with N or C and then the size for a Numbers or Cipher board.");
                }

                expected = VariantSymbolCount;
            }

            if (count == 1 && variant != GameVariants.None && BoardFor(symbol) is null)
            {
                char first = variant == GameVariants.Numbers ? NumbersSymbol : CipherSymbol;
                return Invalid(count, $"A {VariantName(variant)} code's {first} is followed by the board size: 4, 5 or 6.");
            }

            if (count == expected)
            {
                return Invalid(count + 1, string.Create(CultureInfo.InvariantCulture, $"That's too long: {Article(variant)} board code has {expected} characters, not counting dashes."));
            }

            symbols[count++] = symbol;
        }

        if (count < expected)
        {
            return new BoardCodeCheck(
                BoardCodeStatus.Incomplete,
                string.Create(CultureInfo.InvariantCulture, $"{count} of {expected} characters"),
                count,
                null);
        }

        if (Evaluate(symbols, count) != 0)
        {
            return Invalid(count, "That code doesn't add up. Check it for a typo.");
        }

        int sizeIndex = variant == GameVariants.None ? 0 : 1;
        int seedStart = sizeIndex + 1;
        if (symbols[seedStart] >= BoardSeed.LeadingSymbolLimit)
        {
            return Invalid(count, "That isn't a board code Baffleword makes. Check it for a typo.");
        }

        ulong seed = 0UL;
        for (int i = seedStart; i < seedStart + BoardSeed.CodeLength; i++)
        {
            seed = (seed << BoardSeed.BitsPerSymbol) | (uint)symbols[i];
        }

        var code = new BoardCode(BoardFor(symbols[sizeIndex])!.Value, new BoardSeed(seed), variant);
        return new BoardCodeCheck(BoardCodeStatus.Valid, string.Empty, count, code);
    }

    /// <summary>
    /// Tries to read a board code (see <see cref="Check"/> for what is forgiven).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="code">The board code, or the default code when reading fails.</param>
    /// <returns><see langword="true"/> if <paramref name="text"/> is a valid board code.</returns>
    public static bool TryParse([NotNullWhen(true)] string? text, out BoardCode code)
    {
        if (Check(text).Code is { } parsed)
        {
            code = parsed;
            return true;
        }

        code = default;
        return false;
    }

    /// <summary>
    /// Reads a board code.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The board code.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="text"/> is not a valid board code; the message says why.</exception>
    public static BoardCode Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        BoardCodeCheck check = Check(text);
        return check.Code ?? throw new FormatException(check.Status == BoardCodeStatus.Empty ? "A board code cannot be empty." : check.Message);
    }

    /// <summary>
    /// Returns the code as it is shown and shared (<see cref="Text"/>).
    /// </summary>
    /// <returns>The formatted code.</returns>
    public override string ToString() => Text;

    private static int[] Symbols(GameMode board, BoardSeed seed, GameVariants variant)
    {
        bool hasVariant = variant != GameVariants.None;
        int[] symbols = new int[hasVariant ? VariantSymbolCount : SymbolCount];
        int next = 0;
        if (hasVariant)
        {
            symbols[next++] = BoardSeed.DecodeSymbol(variant == GameVariants.Numbers ? NumbersSymbol : CipherSymbol);
        }

        symbols[next++] = GameModeConfig.ForMode(board).GridSize;
        foreach (char symbol in seed.Code)
        {
            symbols[next++] = BoardSeed.DecodeSymbol(symbol);
        }

        // Choose the check symbol so that the whole code evaluates to zero: the last symbol is α · (value of the rest).
        symbols[next] = MultiplyByAlpha(Evaluate(symbols, next));
        return symbols;
    }

    private static string Format(int[] symbols, bool hasVariant)
    {
        var text = new StringBuilder(symbols.Length + 4);
        int seedStart = hasVariant ? 2 : 1;
        for (int i = 0; i < seedStart; i++)
        {
            text.Append(BoardSeed.Alphabet[symbols[i]]);
        }

        for (int i = seedStart; i < symbols.Length; i++)
        {
            if ((i - seedStart) % GroupLength == 0)
            {
                text.Append(Separator);
            }

            text.Append(BoardSeed.Alphabet[symbols[i]]);
        }

        return text.ToString();
    }

    // Horner's rule over GF(32): ((s0·α + s1)·α + s2)... for the first `length` symbols.
    private static int Evaluate(int[] symbols, int length)
    {
        int value = 0;
        for (int i = 0; i < length; i++)
        {
            value = MultiplyByAlpha(value) ^ symbols[i];
        }

        return value;
    }

    private static int MultiplyByAlpha(int value)
    {
        int shifted = value << 1;
        return (shifted & FieldOverflow) != 0 ? shifted ^ FieldPolynomial : shifted;
    }

    private static GameMode? BoardFor(int size)
    {
        foreach (GameMode board in Enum.GetValues<GameMode>())
        {
            if (GameModeConfig.ForMode(board).GridSize == size)
            {
                return board;
            }
        }

        return null;
    }

    private static GameVariants VariantFor(int symbol)
    {
        if (symbol == BoardSeed.DecodeSymbol(NumbersSymbol))
        {
            return GameVariants.Numbers;
        }

        return symbol == BoardSeed.DecodeSymbol(CipherSymbol) ? GameVariants.Cipher : GameVariants.None;
    }

    private static string VariantName(GameVariants variant) => variant == GameVariants.Numbers ? "Numbers" : "Cipher";

    private static string Article(GameVariants variant) => variant switch
    {
        GameVariants.Numbers => "a Numbers",
        GameVariants.Cipher => "a Cipher",
        _ => "a",
    };

    private static bool IsSeparator(char character) =>
        char.IsWhiteSpace(character) || character == Separator || char.GetUnicodeCategory(character) == UnicodeCategory.DashPunctuation;

    private static string NotASymbol(char character)
    {
        string shown = char.IsControl(character) ? "That character" : string.Create(CultureInfo.InvariantCulture, $"'{character}'");
        return char.ToUpperInvariant(character) == 'U'
            ? "Board codes never use U. Check it for a typo."
            : shown + " can't be in a board code. Codes use 0-9 and A-Z (except U).";
    }

    private static BoardCodeCheck Invalid(int count, string message) => new(BoardCodeStatus.Invalid, message, count, null);
}
