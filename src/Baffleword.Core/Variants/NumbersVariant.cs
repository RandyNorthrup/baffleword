// <copyright file="NumbersVariant.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Variants;

using System.Globalization;
using System.Text;

/// <summary>
/// The Numbers variant (<see cref="Setup.GameVariants.Numbers"/>): every letter is shown as its place in the alphabet,
/// A = 1 to Z = 26. The mapping is fixed, so a player learns it as they play. The board, the words and the scoring are
/// unchanged; only what the tiles and the word being traced show is.
/// </summary>
/// <remarks>
/// A two-letter tile (TH, IN, ER, HE, AN, QU) shows both numbers joined by a middle dot, for example <c>20·8</c> for TH
/// and <c>17·21</c> for QU. A word being traced shows each tile's numbers, separated by spaces (<c>20·8 5 14</c>), and a
/// found word is spelled letter by letter (<c>20 8 5 14</c>) next to the word itself.
/// </remarks>
public static class NumbersVariant
{
    /// <summary>The number of the first letter, A.</summary>
    public const int FirstNumber = 1;

    /// <summary>The number of the last letter, Z.</summary>
    public const int LastNumber = 26;

    /// <summary>The middle dot (U+00B7) between the two numbers of a two-letter tile.</summary>
    public const char LetterSeparator = '·';

    /// <summary>The separator between tiles in a traced word, and between letters in a spelled word.</summary>
    public const char TileSeparator = ' ';

    /// <summary>
    /// Gets a letter's number: A is 1 and Z is 26. Lower-case letters count as their capitals.
    /// </summary>
    /// <param name="letter">The letter, A to Z.</param>
    /// <returns>The number, 1 to 26.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="letter"/> is not an ASCII letter.</exception>
    public static int NumberOf(char letter)
    {
        char upper = char.ToUpperInvariant(letter);
        return upper is >= 'A' and <= 'Z'
            ? upper - 'A' + FirstNumber
            : throw new ArgumentOutOfRangeException(nameof(letter), letter, "Only the letters A to Z have a number.");
    }

    /// <summary>
    /// Gets what a tile shows: its letter's number, or for a two-letter tile both numbers joined by a middle dot
    /// (<c>TH</c> is <c>20·8</c>). A blocked tile (no letters) shows nothing.
    /// </summary>
    /// <param name="face">The tile's letters, for example <c>A</c>, <c>QU</c> or an empty string.</param>
    /// <returns>The numbers the tile shows.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="face"/> has a character that is not a letter.</exception>
    public static string FaceText(string face)
    {
        ArgumentNullException.ThrowIfNull(face);
        return Join(face, LetterSeparator);
    }

    /// <summary>
    /// Spells a word in numbers, one per letter, separated by spaces: <c>THEN</c> is <c>20 8 5 14</c>.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The word's numbers.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="word"/> has a character that is not a letter.</exception>
    public static string Spell(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        return Join(word, TileSeparator);
    }

    /// <summary>
    /// Gets what a word being traced shows: each tile's numbers (<see cref="FaceText"/>), separated by spaces, so a
    /// two-letter tile stays together: TH, E, N is <c>20·8 5 14</c>.
    /// </summary>
    /// <param name="faces">The traced tiles' letters, in order.</param>
    /// <returns>The traced word in numbers.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A tile has a character that is not a letter.</exception>
    public static string TraceText(IEnumerable<string> faces)
    {
        ArgumentNullException.ThrowIfNull(faces);
        return string.Join(TileSeparator, faces.Where(face => face.Length > 0).Select(FaceText));
    }

    private static string Join(string letters, char separator)
    {
        var text = new StringBuilder(letters.Length * 3);
        foreach (char letter in letters)
        {
            if (text.Length > 0)
            {
                text.Append(separator);
            }

            text.Append(NumberOf(letter).ToString(CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }
}
