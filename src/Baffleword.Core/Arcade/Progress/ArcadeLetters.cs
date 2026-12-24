// <copyright file="ArcadeLetters.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The letters a session or a run used, written as a short text: each letter once, upper case, in alphabetical order
/// (<c>"AEJNPQSTUXZ"</c>). Both letters of a two-letter face count, since a word is read letter by letter.
/// </summary>
public static class ArcadeLetters
{
    /// <summary>
    /// Gets the letters some words used.
    /// </summary>
    /// <param name="words">The words.</param>
    /// <returns>Each letter once, in alphabetical order; characters that are not letters are left out.</returns>
    public static string Of(IEnumerable<string> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        return new string([.. words.SelectMany(word => word).Select(char.ToUpperInvariant).Where(char.IsAsciiLetterUpper).Distinct().Order()]);
    }

    /// <summary>
    /// Gets a value indicating whether some letters include every one of others.
    /// </summary>
    /// <param name="letters">The letters used.</param>
    /// <param name="wanted">The letters looked for.</param>
    /// <returns><see langword="true"/> when every wanted letter was used.</returns>
    public static bool IncludeAll(string letters, string wanted)
    {
        ArgumentNullException.ThrowIfNull(letters);
        ArgumentNullException.ThrowIfNull(wanted);
        return wanted.All(letter => letters.Contains(letter, StringComparison.Ordinal));
    }
}
