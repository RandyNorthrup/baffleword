// <copyright file="CipherKey.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Variants;

using Baffleword.Core.Random;

/// <summary>
/// The key of one Cipher round: a one-to-one mapping between the 26 letters and the 26 symbols of
/// <see cref="CipherSymbols"/>, so every letter has its own symbol and no symbol is used twice.
/// </summary>
/// <remarks>
/// <see cref="Draw"/> deals the symbols to the letters A to Z with a Fisher-Yates shuffle
/// (<see cref="RandomSourceExtensions.Shuffle{T}(IRandomSource, Span{T})"/>), taking 25 draws. A round's key is drawn
/// from its board seed on a stream of its own (<see cref="CipherBoard.Start(Models.GameBoard, ulong)"/>), so the same
/// board code always brings back the same key.
/// </remarks>
public sealed class CipherKey : IEquatable<CipherKey>
{
    private readonly int[] _symbolByLetter;
    private readonly char[] _letterBySymbol;

    private CipherKey(int[] symbolByLetter)
    {
        _symbolByLetter = symbolByLetter;
        _letterBySymbol = new char[CipherSymbols.Count];
        for (int letter = 0; letter < symbolByLetter.Length; letter++)
        {
            _letterBySymbol[symbolByLetter[letter]] = (char)('A' + letter);
        }
    }

    /// <summary>
    /// Gets each letter's symbol, A first: the symbol of letter <c>L</c> is at index <c>L - 'A'</c>.
    /// </summary>
    public IReadOnlyList<int> SymbolsByLetter => _symbolByLetter;

    /// <summary>
    /// Deals a key: the 26 symbols shuffled onto the letters A to Z.
    /// </summary>
    /// <param name="random">The random source; the deal takes 25 draws from it.</param>
    /// <returns>The key.</returns>
    public static CipherKey Draw(IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(random);
        int[] symbols = [.. Enumerable.Range(0, CipherSymbols.Count)];
        random.Shuffle(symbols.AsSpan());
        return new CipherKey(symbols);
    }

    /// <summary>
    /// Gets a letter's symbol.
    /// </summary>
    /// <param name="letter">The letter, A to Z in either case.</param>
    /// <returns>The symbol number, 0 to 25.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="letter"/> is not an ASCII letter.</exception>
    public int SymbolOf(char letter) => _symbolByLetter[NumbersVariant.NumberOf(letter) - NumbersVariant.FirstNumber];

    /// <summary>
    /// Gets the letter a symbol stands for.
    /// </summary>
    /// <param name="symbol">The symbol number, 0 to 25.</param>
    /// <returns>The letter, upper case.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="symbol"/> is not 0 to 25.</exception>
    public char LetterOf(int symbol)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(symbol);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(symbol, CipherSymbols.Count);
        return _letterBySymbol[symbol];
    }

    /// <inheritdoc/>
    public bool Equals(CipherKey? other) => other is not null && _symbolByLetter.AsSpan().SequenceEqual(other._symbolByLetter);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CipherKey);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        foreach (int symbol in _symbolByLetter)
        {
            hash.Add(symbol);
        }

        return hash.ToHashCode();
    }
}
