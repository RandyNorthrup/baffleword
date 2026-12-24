// <copyright file="BoardSeed.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Random;

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;

/// <summary>
/// Identifies one board: a 64-bit seed with a short code that players can share.
/// </summary>
/// <remarks>
/// <para>
/// The code is the seed written in Crockford base32 (<c>0123456789ABCDEFGHJKMNPQRSTVWXYZ</c>), most significant
/// symbol first, always <see cref="CodeLength"/> symbols long. The first symbol carries only the top 4 bits, so it
/// is always 0-9 or A-F. For example, seed 42 is <c>000000000001A</c>.
/// </para>
/// <para>
/// Parsing follows Crockford's decoding rules: letters are case-insensitive, hyphens are ignored, I and L read as 1
/// and O reads as 0. U and every other character are rejected. Leading and trailing white space is ignored.
/// </para>
/// </remarks>
public readonly struct BoardSeed : IEquatable<BoardSeed>
{
    /// <summary>
    /// The number of symbols in a board code, not counting hyphens.
    /// </summary>
    public const int CodeLength = 13;

    /// <summary>
    /// The Crockford base32 alphabet, in symbol order. <see cref="BoardCode"/> writes its symbols from it too.
    /// </summary>
    internal const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>
    /// The number of bits one symbol carries.
    /// </summary>
    internal const int BitsPerSymbol = 5;

    /// <summary>
    /// The first symbol of a code carries only the top 4 bits of the seed, so it must be below this value (0-F).
    /// </summary>
    internal const int LeadingSymbolLimit = 1 << (64 - ((CodeLength - 1) * BitsPerSymbol));

    private const ulong SymbolMask = 0x1F;
    private const char Separator = '-';

    /// <summary>
    /// Initializes a new instance of the <see cref="BoardSeed"/> struct.
    /// </summary>
    /// <param name="value">The 64-bit seed. Every value is valid.</param>
    public BoardSeed(ulong value)
    {
        Value = value;
    }

    /// <summary>
    /// Gets the 64-bit seed.
    /// </summary>
    public ulong Value { get; }

    /// <summary>
    /// Gets the canonical shareable code: <see cref="CodeLength"/> upper-case Crockford base32 symbols.
    /// </summary>
    public string Code => Encode(Value);

    /// <summary>
    /// Determines whether two seeds are equal.
    /// </summary>
    /// <param name="left">The first seed.</param>
    /// <param name="right">The second seed.</param>
    /// <returns><see langword="true"/> if both seeds have the same value.</returns>
    public static bool operator ==(BoardSeed left, BoardSeed right) => left.Equals(right);

    /// <summary>
    /// Determines whether two seeds differ.
    /// </summary>
    /// <param name="left">The first seed.</param>
    /// <param name="right">The second seed.</param>
    /// <returns><see langword="true"/> if the seeds have different values.</returns>
    public static bool operator !=(BoardSeed left, BoardSeed right) => !left.Equals(right);

    /// <summary>
    /// Creates a seed from fresh entropy (<see cref="RandomNumberGenerator"/>).
    /// </summary>
    /// <returns>A new random seed.</returns>
    public static BoardSeed CreateRandom()
    {
        Span<byte> entropy = stackalloc byte[sizeof(ulong)];
        RandomNumberGenerator.Fill(entropy);
        return new BoardSeed(BinaryPrimitives.ReadUInt64LittleEndian(entropy));
    }

    /// <summary>
    /// Parses a board code.
    /// </summary>
    /// <param name="code">The code, for example <c>000000000001A</c> or <c>0000-0000-0001a</c>.</param>
    /// <returns>The seed the code identifies.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="code"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException">
    /// <paramref name="code"/> is empty, has a character outside the alphabet, does not have exactly
    /// <see cref="CodeLength"/> symbols, or starts with a symbol above F. The message says which.
    /// </exception>
    public static BoardSeed Parse(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        string? error = TryDecode(code, out ulong value);
        return error is null ? new BoardSeed(value) : throw new FormatException(error);
    }

    /// <summary>
    /// Tries to parse a board code.
    /// </summary>
    /// <param name="code">The code to parse.</param>
    /// <param name="seed">The parsed seed, or the default seed when parsing fails.</param>
    /// <returns><see langword="true"/> if <paramref name="code"/> is a valid board code.</returns>
    public static bool TryParse([NotNullWhen(true)] string? code, out BoardSeed seed)
    {
        if (code is not null && TryDecode(code, out ulong value) is null)
        {
            seed = new BoardSeed(value);
            return true;
        }

        seed = default;
        return false;
    }

    /// <inheritdoc/>
    public bool Equals(BoardSeed other) => Value == other.Value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BoardSeed other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Value.GetHashCode();

    /// <summary>
    /// Returns the canonical shareable code.
    /// </summary>
    /// <returns>The same value as <see cref="Code"/>.</returns>
    public override string ToString() => Code;

    /// <summary>
    /// Reads one Crockford base32 symbol: letters in either case, O as 0, I and L as 1.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>The symbol's value, 0 to 31, or -1 when the character is not a symbol (U among them).</returns>
    internal static int DecodeSymbol(char character)
    {
        char upper = char.IsAsciiLetterLower(character) ? (char)(character - ('a' - 'A')) : character;
        return upper switch
        {
            'O' => 0,
            'I' or 'L' => 1,
            _ => Alphabet.IndexOf(upper, StringComparison.Ordinal),
        };
    }

    private static string Encode(ulong value)
    {
        Span<char> symbols = stackalloc char[CodeLength];
        ulong remaining = value;
        for (int i = CodeLength - 1; i >= 0; i--)
        {
            symbols[i] = Alphabet[(int)(remaining & SymbolMask)];
            remaining >>= BitsPerSymbol;
        }

        return new string(symbols);
    }

    private static string? TryDecode(string code, out ulong value)
    {
        value = 0UL;
        ReadOnlySpan<char> text = code.AsSpan().TrimStart();
        int offset = code.Length - text.Length;
        text = text.TrimEnd();
        if (text.IsEmpty)
        {
            return "A board code cannot be empty.";
        }

        int symbolCount = 0;
        int leadingSymbol = 0;
        char leadingCharacter = '0';
        ulong decoded = 0UL;
        for (int i = 0; i < text.Length; i++)
        {
            char character = text[i];
            if (character == Separator)
            {
                continue;
            }

            int symbol = DecodeSymbol(character);
            if (symbol < 0)
            {
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"'{character}' at position {offset + i + 1} is not a board-code character. Codes use 0-9 and A-Z except U; hyphens are ignored.");
            }

            if (symbolCount == 0)
            {
                leadingSymbol = symbol;
                leadingCharacter = character;
            }

            decoded = (decoded << BitsPerSymbol) | (uint)symbol;
            symbolCount++;
        }

        if (symbolCount != CodeLength)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"A board code has {CodeLength} characters, not counting hyphens, but this one has {symbolCount}.");
        }

        if (leadingSymbol >= LeadingSymbolLimit)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"A board code must start with 0-9 or A-F, not '{leadingCharacter}'.");
        }

        value = decoded;
        return null;
    }
}
