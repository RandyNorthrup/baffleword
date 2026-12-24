// <copyright file="RemainingWordsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Models;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// The Casual words-left counts: the board's words per length, and how many of each are still to find.
/// </summary>
public sealed class RemainingWordsTests
{
    private static readonly string[] _board = ["ANT", "ARE", "EAR", "RATE", "TEAR", "TREAT", "QUITE", "RATTLE", "QUIETER"];

    [Fact]
    public void ByLength_CountsEveryLength_WithNothingFound()
    {
        RemainingWords.ByLength(_board, []).Should().Equal(
            new WordLengthGroup(3, 3, 0),
            new WordLengthGroup(4, 2, 0),
            new WordLengthGroup(5, 2, 0),
            new WordLengthGroup(6, 1, 0),
            new WordLengthGroup(7, 1, 0));
    }

    [Fact]
    public void ByLength_SubtractsEachFoundWordFromItsOwnLength_Exactly()
    {
        IReadOnlyList<WordLengthGroup> groups = RemainingWords.ByLength(_board, ["ear", "TEAR", "QUITE", "RATTLE"]);

        groups.Select(g => (g.Length, g.Remaining)).Should().Equal((3, 2), (4, 1), (5, 1), (6, 0), (7, 1));
        groups.Single(g => g.Length == 6).IsComplete.Should().BeTrue();
        groups.Where(g => g.Length != 6).Should().OnlyContain(g => !g.IsComplete);
    }

    [Fact]
    public void ByLength_CountsAQuTileAsTwoLetters()
    {
        // QUITE is traced through four tiles (QU, I, T, E) but is a five-letter word.
        RemainingWords.ByLength(["QUITE"], []).Single().Length.Should().Be(5);
    }

    [Fact]
    public void ByLength_IgnoresDuplicatesAndWordsThatAreNotOnTheBoard()
    {
        IReadOnlyList<WordLengthGroup> groups = RemainingWords.ByLength(_board, ["ANT", "ant", "ANT", "ZEBRA", "TEAT"]);

        groups.Single(g => g.Length == 3).Should().Be(new WordLengthGroup(3, 3, 1));
        groups.Sum(g => g.Found).Should().Be(1);
    }

    [Fact]
    public void ByLength_AllFound_LeavesNothing()
    {
        RemainingWords.ByLength(_board, _board).Should().OnlyContain(g => g.Remaining == 0 && g.IsComplete);
    }

    [Fact]
    public void ByLength_AnEmptyBoard_HasNoGroups()
    {
        RemainingWords.ByLength([], ["ANT"]).Should().BeEmpty();
    }
}
