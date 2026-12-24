// <copyright file="QuietWords.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Dictionary;

using System.Collections.Frozen;

/// <summary>
/// The slurs and strong profanity on the tournament word list. They score like any other word when a player traces
/// them, and results list them like any other, but the game never sets one as a hint, a Golden Word or a riddle.
/// </summary>
/// <remarks>The list is generated with the dictionary by <c>tools/wordlist/build_wordlist.py</c>.</remarks>
public static class QuietWords
{
    private const string ResourceName = "Baffleword.Core.Dictionary.quiet-words.txt";

    private static readonly Lazy<FrozenSet<string>> _words = new(Load);

    /// <summary>Tells whether the game may ask the player to find a word.</summary>
    /// <param name="word">The word, in any case.</param>
    /// <returns><see langword="false"/> for a word the game leaves to the player.</returns>
    public static bool MayAsk(string word) => !_words.Value.Contains(word);

    private static FrozenSet<string> Load()
    {
        using Stream stream = typeof(QuietWords).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The resource {ResourceName} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    }
}
