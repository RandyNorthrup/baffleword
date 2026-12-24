// <copyright file="CipherSymbols.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Variants;

/// <summary>
/// The 26 symbols a Cipher round shows instead of letters, by number (0 to 25). The app draws each one as a vector
/// shape; this list gives them their spoken names, so a screen reader can tell them apart without giving away a letter.
/// </summary>
/// <remarks>
/// The set mixes solid shapes (disc, triangle, diamond...), line marks (plus, bars, wave...) and a few emblems (heart,
/// crown, ankh), chosen so no two look alike at a glance and none looks like a Latin letter or a digit. The numbers are
/// stable: <see cref="CipherKey"/> stores them, and the app's drawings are indexed by them.
/// </remarks>
public static class CipherSymbols
{
    /// <summary>The number of symbols: one for each letter.</summary>
    public const int Count = 26;

    /// <summary>
    /// Gets the symbols' spoken names, by symbol number.
    /// </summary>
    public static IReadOnlyList<string> Names { get; } =
    [
        "disc",
        "triangle",
        "framed dot",
        "diamond",
        "star",
        "hourglass",
        "bolt",
        "dome",
        "heart",
        "crown",
        "crescent",
        "leaf",
        "plus",
        "asterisk",
        "bars",
        "wave",
        "trident",
        "arrow",
        "infinity",
        "hash",
        "ringed cross",
        "three dots",
        "open triangle",
        "spiral",
        "ankh",
        "house",
    ];

    /// <summary>
    /// Gets the spoken name of a symbol.
    /// </summary>
    /// <param name="symbol">The symbol number, 0 to 25.</param>
    /// <returns>The name, for example "hourglass".</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="symbol"/> is not 0 to 25.</exception>
    public static string NameOf(int symbol)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(symbol);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(symbol, Count);
        return Names[symbol];
    }
}
