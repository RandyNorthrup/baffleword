// <copyright file="ShippedWordListTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Dictionary;

using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Baffleword.Core.Dictionary;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The shipped dictionary, <c>src/Baffleword.App/Assets/WordLists/english.txt</c>, holds exactly the playable words of
/// the North American tournament list (NWL2023), as <c>tools/wordlist/build_wordlist.py</c> writes them. These tests
/// read the file the App embeds and load it the way the App does (word list loader, then trie).
/// </summary>
public sealed class ShippedWordListTests
{
    /// <summary>The tournament list's 196,601 words less its 107 two-letter ones, which are too short to play.</summary>
    private const int ExpectedWordCount = 196_494;

    /// <summary>SHA-256 of the file, so no word can go missing or slip in unnoticed.</summary>
    private const string ExpectedHash = "ae53fdba5afda20aa6425ba91bd0d0f35549b4c318ae4edc0a0dd9b0c5108e66";

    private const int MinLetters = 3;
    private const int MaxLetters = 15;

    private static readonly Lazy<ShippedList> _shipped = new(ShippedList.Load);

    [Fact]
    public void List_IsTheTournamentListWordForWord()
    {
        _shipped.Value.Lines.Should().HaveCount(ExpectedWordCount);
        _shipped.Value.Hash.Should().Be(ExpectedHash, "the dictionary has every playable tournament word and nothing else");
    }

    [Fact]
    public void File_UsesLfLineEndingsAndEndsWithANewline()
    {
        string text = _shipped.Value.Text;

        text.Should().NotContain("\r", "the list uses LF line endings only");
        text.Should().EndWith("\n", "the last word is followed by a newline");
    }

    [Fact]
    public void EveryLine_IsALowercaseWordOfThreeToFifteenLetters()
    {
        List<string> invalid = _shipped.Value.Lines.Where(line => !IsGameWord(line)).Take(20).ToList();

        invalid.Should().BeEmpty("every line must be lowercase a-z only, {0} to {1} letters", MinLetters, MaxLetters);
    }

    [Fact]
    public void Lines_AreSortedOrdinally()
    {
        IReadOnlyList<string> lines = _shipped.Value.Lines;
        int firstOutOfOrder = Enumerable.Range(1, lines.Count - 1)
            .FirstOrDefault(i => string.CompareOrdinal(lines[i - 1], lines[i]) > 0);

        firstOutOfOrder.Should().Be(
            0,
            "the list must be sorted by byte value, but line {0} ('{1}') comes after '{2}'",
            firstOutOfOrder + 1,
            firstOutOfOrder > 0 ? lines[firstOutOfOrder] : string.Empty,
            firstOutOfOrder > 0 ? lines[firstOutOfOrder - 1] : string.Empty);
    }

    [Fact]
    public void Lines_HaveNoDuplicates()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        List<string> duplicates = _shipped.Value.Lines.Where(line => !seen.Add(line)).Take(20).ToList();

        duplicates.Should().BeEmpty("every word appears once");
    }

    [Fact]
    public void LoadingLikeTheApp_KeepsEveryLine()
    {
        ShippedList shipped = _shipped.Value;

        shipped.LoadedWords.Should().HaveCount(shipped.Lines.Count, "WordListLoader must not drop any line");
        shipped.Trie.WordCount.Should().Be(shipped.Lines.Count, "the trie must accept every word once");
    }

    [Theory]
    [InlineData("cat")]
    [InlineData("dog")]
    [InlineData("house")]
    [InlineData("quiz")]
    [InlineData("queen")]
    [InlineData("rhythm")]
    [InlineData("jazz")]
    public void List_ContainsCommonWord(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        _shipped.Value.Trie.IsValidWord(word.ToUpperInvariant()).Should().BeTrue("'{0}' is a common English word", word);
    }

    /// <summary>Tournament words that the earlier dictionary turned down.</summary>
    /// <param name="word">A word of the tournament list.</param>
    [Theory]
    [InlineData("boggle")]
    [InlineData("bogglers")]
    [InlineData("lewk")]
    [InlineData("pickleballer")]
    [InlineData("microarray")]
    [InlineData("stompier")]
    [InlineData("unfollows")]
    public void List_ContainsTournamentWord(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        _shipped.Value.Trie.IsValidWord(word.ToUpperInvariant()).Should().BeTrue("'{0}' is on the tournament list", word);
    }

    [Fact]
    public void QuietWords_AreAllPlayable()
    {
        List<string> quiet = [.. _shipped.Value.Lines.Where(word => !QuietWords.MayAsk(word))];

        quiet.Should().HaveCount(299, "every word the game won't ask for is still in the dictionary");
        quiet.Should().OnlyContain(word => _shipped.Value.Trie.IsValidWord(word.ToUpperInvariant()));
    }

    private static bool IsGameWord(string line) =>
        line.Length is >= MinLetters and <= MaxLetters && line.All(char.IsAsciiLetterLower);

    /// <summary>
    /// The shipped list, read once per test run.
    /// </summary>
    private sealed class ShippedList
    {
        private ShippedList(string text, string hash, IReadOnlyList<string> lines, IReadOnlyList<string> loadedWords, TrieDictionaryProvider trie)
        {
            Text = text;
            Hash = hash;
            Lines = lines;
            LoadedWords = loadedWords;
            Trie = trie;
        }

        /// <summary>
        /// Gets the decoded file content.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// Gets the SHA-256 of the file, in lowercase hex.
        /// </summary>
        public string Hash { get; }

        /// <summary>
        /// Gets the lines of the file, without the empty string after the final newline.
        /// </summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>
        /// Gets the words <see cref="WordListLoader"/> returns for the file.
        /// </summary>
        public IReadOnlyList<string> LoadedWords { get; }

        /// <summary>
        /// Gets the trie loaded with <see cref="LoadedWords"/>, as the App loads it.
        /// </summary>
        public TrieDictionaryProvider Trie { get; }

        public static ShippedList Load()
        {
            string path = Path.Combine(RepositoryRoot(), "src", "Baffleword.App", "Assets", "WordLists", "english.txt");

            // Strict decoding: invalid UTF-8 throws instead of turning into replacement characters.
            string text = File.ReadAllText(path, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true));
            List<string> lines = [.. text.Split('\n')];
            if (lines.Count > 0 && lines[^1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }

            List<string> loadedWords;
            using (FileStream stream = File.OpenRead(path))
            {
                loadedWords = [.. new WordListLoader(NullLogger<WordListLoader>.Instance).LoadFromStream(stream)];
            }

            var trie = new TrieDictionaryProvider();
            trie.LoadWords(loadedWords);
            return new ShippedList(text, Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))), lines, loadedWords, trie);
        }

        private static string RepositoryRoot()
        {
            DirectoryInfo? directory = new(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Baffleword.sln")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("Baffleword.sln not found");
        }
    }
}
