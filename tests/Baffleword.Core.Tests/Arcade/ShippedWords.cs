// <copyright file="ShippedWords.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using Baffleword.Core.Dictionary;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// The game's shipped dictionary, loaded once the way the app loads it, for arcade tests on real boards.
/// </summary>
internal static class ShippedWords
{
    private static readonly Lazy<TrieDictionaryProvider> _dictionary = new(Load);

    /// <summary>Gets the shipped dictionary.</summary>
    public static TrieDictionaryProvider Dictionary => _dictionary.Value;

    private static TrieDictionaryProvider Load()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Baffleword.sln")))
        {
            directory = directory.Parent;
        }

        string root = directory?.FullName ?? throw new InvalidOperationException("Baffleword.sln not found");
        using FileStream stream = File.OpenRead(Path.Combine(root, "src", "Baffleword.App", "Assets", "WordLists", "english.txt"));
        var trie = new TrieDictionaryProvider();
        trie.LoadWords(new WordListLoader(NullLogger<WordListLoader>.Instance).LoadFromStream(stream));
        return trie;
    }
}
